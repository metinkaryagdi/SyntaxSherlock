import json
import os
import signal
import sys
import time
import traceback
from datetime import datetime, timezone

import pika

from scanner import build_runtime_report, load_model


sys.stdout.reconfigure(line_buffering=True)

MODEL_PATH = os.path.join(os.path.dirname(__file__), "syntax_sherlock_model.pkl")

RABBITMQ_HOST = os.getenv("RABBITMQ_HOST", "localhost")
RABBITMQ_PORT = int(os.getenv("RABBITMQ_PORT", "5672"))
RABBITMQ_USER = os.getenv("RABBITMQ_USER", "guest")
RABBITMQ_PASS = os.getenv("RABBITMQ_PASS", "guest")
RABBITMQ_VHOST = os.getenv("RABBITMQ_VHOST", "/")

INPUT_EXCHANGE = os.getenv("INPUT_EXCHANGE", "code.events")
INPUT_ROUTING_KEY = os.getenv("INPUT_ROUTING_KEY", "code.submitted")
INPUT_QUEUE = os.getenv("INPUT_QUEUE", "runtimeriskworker.code.submitted")

OUTPUT_EXCHANGE = os.getenv("OUTPUT_EXCHANGE", "analysis.events")

PREFETCH_COUNT = int(os.getenv("PREFETCH_COUNT", "1"))
RETRY_DELAY_SEC = int(os.getenv("RETRY_DELAY_SEC", "5"))

_should_stop = False
_model_payload = None


def _handle_sigterm(_signo, _frame):
    global _should_stop
    _should_stop = True


signal.signal(signal.SIGTERM, _handle_sigterm)
signal.signal(signal.SIGINT, _handle_sigterm)


def load_runtime_model():
    global _model_payload
    if _model_payload is None:
        _model_payload = load_model(MODEL_PATH)
        print("Runtime model loaded.")
    return _model_payload


def build_event(submission_id, language, status, summary, issues, error_message=None):
    payload = {
        "submissionId": submission_id,
        "language": language,
        "analyzer": "runtime",
        "status": status,
        "summary": summary,
        "issues": issues,
        "calculatedAt": datetime.now(timezone.utc).isoformat(),
    }

    if error_message:
        payload["errorMessage"] = error_message

    return payload


def publish_event(channel, routing_key, event):
    channel.basic_publish(
        exchange=OUTPUT_EXCHANGE,
        routing_key=routing_key,
        body=json.dumps(event).encode("utf-8"),
        properties=pika.BasicProperties(content_type="application/json", delivery_mode=2),
    )
    print(f"Published {routing_key} for {event.get('submissionId')}")


def process_message(channel, method, _properties, body):
    try:
        message = json.loads(body)
        submission_id = message.get("SubmissionId") or message.get("submissionId")
        file_path = message.get("FilePath") or message.get("filePath")
        language = (message.get("Language") or message.get("language") or "unknown").lower()

        if not submission_id or not file_path:
            raise ValueError("SubmissionId or FilePath missing.")

        if language != "python":
            event = build_event(
                submission_id,
                language,
                "skipped",
                {
                    "totalFindings": 0,
                    "definiteErrorCount": 0,
                    "suspiciousCount": 0,
                    "highestRiskScore": 0.0,
                    "runtimeRiskScore": 0,
                },
                [],
            )
            publish_event(channel, "runtime.skipped", event)
            channel.basic_ack(delivery_tag=method.delivery_tag)
            return

        if not os.path.exists(file_path):
            event = build_event(
                submission_id,
                language,
                "failed",
                {
                    "totalFindings": 0,
                    "definiteErrorCount": 0,
                    "suspiciousCount": 0,
                    "highestRiskScore": 0.0,
                    "runtimeRiskScore": 0,
                },
                [],
                error_message="Source file not found.",
            )
            publish_event(channel, "runtime.failed", event)
            channel.basic_ack(delivery_tag=method.delivery_tag)
            return

        with open(file_path, "r", encoding="utf-8-sig") as handle:
            source_code = handle.read()

        model_payload = load_runtime_model()
        summary, findings = build_runtime_report(source_code, model_payload)
        event = build_event(submission_id, language, "completed", summary, findings)
        publish_event(channel, "runtime.completed", event)
        channel.basic_ack(delivery_tag=method.delivery_tag)
    except Exception as exc:
        submission_id = "unknown"
        language = "unknown"
        try:
            parsed = json.loads(body)
            submission_id = parsed.get("SubmissionId") or parsed.get("submissionId") or submission_id
            language = parsed.get("Language") or parsed.get("language") or language
        except Exception:
            pass

        print(f"RuntimeRiskWorker failed for {submission_id}: {exc}")
        traceback.print_exc()

        failure_event = build_event(
            submission_id,
            language,
            "failed",
            {
                "totalFindings": 0,
                "definiteErrorCount": 0,
                "suspiciousCount": 0,
                "highestRiskScore": 0.0,
                "runtimeRiskScore": 0,
            },
            [],
            error_message=str(exc),
        )
        publish_event(channel, "runtime.failed", failure_event)
        channel.basic_ack(delivery_tag=method.delivery_tag)


def connect_and_consume():
    credentials = pika.PlainCredentials(RABBITMQ_USER, RABBITMQ_PASS)
    parameters = pika.ConnectionParameters(
        host=RABBITMQ_HOST,
        port=RABBITMQ_PORT,
        virtual_host=RABBITMQ_VHOST,
        credentials=credentials,
        heartbeat=30,
        blocked_connection_timeout=60,
    )

    connection = pika.BlockingConnection(parameters)
    channel = connection.channel()

    channel.exchange_declare(exchange=INPUT_EXCHANGE, exchange_type="topic", durable=True)
    channel.exchange_declare(exchange=OUTPUT_EXCHANGE, exchange_type="topic", durable=True)
    channel.queue_declare(queue=INPUT_QUEUE, durable=True)
    channel.queue_bind(exchange=INPUT_EXCHANGE, queue=INPUT_QUEUE, routing_key=INPUT_ROUTING_KEY)

    channel.basic_qos(prefetch_count=PREFETCH_COUNT)
    channel.basic_consume(queue=INPUT_QUEUE, on_message_callback=process_message, auto_ack=False)

    print(f"Waiting for messages on {INPUT_QUEUE}")

    try:
        channel.start_consuming()
    finally:
        if channel.is_open:
            try:
                channel.close()
            except Exception:
                pass
        if connection.is_open:
            try:
                connection.close()
            except Exception:
                pass


def main():
    print("RuntimeRiskWorker starting...")
    load_runtime_model()

    while not _should_stop:
        try:
            connect_and_consume()
        except Exception as exc:
            if _should_stop:
                break
            print(f"RuntimeRiskWorker disconnected: {exc}. Retrying in {RETRY_DELAY_SEC}s")
            time.sleep(RETRY_DELAY_SEC)

    print("RuntimeRiskWorker stopped.")


if __name__ == "__main__":
    main()
