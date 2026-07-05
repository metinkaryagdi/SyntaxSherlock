# SyntaxSherlock

**A microservices-based Python code-analysis platform that explains errors in Turkish** — checks code for PEP 8 compliance and static-analysis issues, then reports back with Turkish explanations and fix suggestions instead of raw linter output.

> 🔀 **This is v1.** [@GokhanGuclu](https://github.com/GokhanGuclu) and I later extended this into **[SyntaxSherlock-RuntimeError](https://github.com/GokhanGuclu/SyntaxSherlock-RuntimeError)**, which goes beyond style checking to **predict runtime errors before execution** using a Random Forest model. That's the actively developed version — this repo is kept as the v1 reference.

![.NET 9](https://img.shields.io/badge/.NET_9-512BD4?logo=dotnet&logoColor=white)
![React](https://img.shields.io/badge/React_18-61DAFB?logo=react&logoColor=black)
![TypeScript](https://img.shields.io/badge/TypeScript-3178C6?logo=typescript&logoColor=white)
![Python](https://img.shields.io/badge/Python-3776AB?logo=python&logoColor=white)
![RabbitMQ](https://img.shields.io/badge/RabbitMQ-FF6600?logo=rabbitmq&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?logo=postgresql&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-2496ED?logo=docker&logoColor=white)

---

## What it does

You upload a Python file, and instead of getting flake8's raw English output, you get a scored report — code-quality grade, error/warning/info counts, and **each issue explained in Turkish** with a bad-example/good-example pair and a concrete fix suggestion.

## Architecture

Five services, communicating asynchronously through RabbitMQ so linting never blocks the upload request:

```mermaid
flowchart LR
    FE["React + TypeScript<br/>Frontend"]
    GW["Gateway API<br/>YARP proxy"]
    Sub["Submission API<br/>.NET 9"]
    Bus[("RabbitMQ")]
    Lint["Linter Worker<br/>Python · flake8"]
    Metrics["Metrics Worker<br/>.NET 9"]
    Rep["Report API<br/>.NET 9"]
    DB[("PostgreSQL")]

    FE -->|upload| GW --> Sub
    Sub -->|publish event| Bus
    Bus --> Lint
    Bus --> Metrics
    Lint --> Rep
    Metrics --> DB
    Rep --> DB
    FE -->|fetch report| GW --> Rep
```

| Service | Stack | Responsibility |
| --- | --- | --- |
| **Gateway API** | .NET 9, YARP | Reverse proxy, routing, CORS |
| **Submission API** | .NET 9 | File upload/validation, publishes analysis-requested events |
| **Linter Worker** | Python, flake8/pycodestyle/pyflakes/mccabe | Runs the actual static analysis, maps results to Turkish explanations |
| **Metrics Worker** | .NET 9 (background service) | Computes code-quality score & grade, persists metrics |
| **Report API** | .NET 9, EF Core | Stores and serves analysis reports |
| **Frontend** | React 18, TypeScript, Vite | Drag-and-drop upload, live analysis status, detailed report view |

Data: PostgreSQL, one database per concern (`syntaxsherlock_report`, `syntaxsherlock_metrics`). All services run via Docker Compose.

## Team

Built together with [@GokhanGuclu](https://github.com/GokhanGuclu):

- **@GokhanGuclu** — Frontend (React/TypeScript)
- **@metinkaryagdi** — Backend services & Docker/infra (.NET 9, RabbitMQ, PostgreSQL, containerization)

## Running locally

```bash
git clone https://github.com/metinkaryagdi/SyntaxSherlock.git
cd SyntaxSherlock/infra
docker compose up -d

cd ../frontend
npm install
npm run dev
```

- Frontend: `http://localhost:3000`
- API Gateway: `http://localhost:5000`
- RabbitMQ management UI: `http://localhost:15672`

---

*See [SyntaxSherlock-RuntimeError](https://github.com/GokhanGuclu/SyntaxSherlock-RuntimeError) for the current, actively developed version of this project.*
