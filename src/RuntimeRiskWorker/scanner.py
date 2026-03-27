import ast
import os
from typing import Any, Dict, List, Set, Tuple

import joblib
import pandas as pd


def load_model(model_path: str):
    if not os.path.exists(model_path):
        raise FileNotFoundError(f"Model file not found: {model_path}")
    payload = joblib.load(model_path)
    _force_single_thread(payload.get("model"))
    return payload


def _force_single_thread(model: Any):
    if model is None:
        return

    _set_n_jobs(model, 1)
    _set_n_jobs(getattr(model, "estimator", None), 1)

    for calibrated in getattr(model, "calibrated_classifiers_", []):
        _set_n_jobs(getattr(calibrated, "estimator", None), 1)


def _set_n_jobs(target: Any, value: int):
    if target is not None and hasattr(target, "n_jobs"):
        target.n_jobs = value


class FeatureExtractor(ast.NodeVisitor):
    def __init__(self, source: str):
        self.source = source
        self.rows: List[Dict[str, Any]] = []
        self.loop_depth = 0
        self.func_depth = 0
        self.try_depth = 0
        self.current_func_params: Set[str] = set()
        self.loop_vars: List[Set[str]] = []
        self.active_guards: Set[str] = set()

    def _is_loop_var(self, name: str) -> int:
        return int(any(name in level for level in self.loop_vars))

    def _is_param(self, name: str) -> int:
        return int(name in self.current_func_params)

    def _is_guarded(self, name: str) -> int:
        return int(name in self.active_guards)

    def _snippet(self, node: ast.AST) -> str:
        try:
            segment = ast.get_source_segment(self.source, node)
            if segment:
                return " ".join(segment.split())
        except Exception:
            pass
        return "<?>"

    @staticmethod
    def _get_literal_value(node: ast.AST):
        if isinstance(node, ast.Constant):
            return node.value
        return None

    def visit_FunctionDef(self, node: ast.FunctionDef):
        self.func_depth += 1
        old_params = self.current_func_params.copy()
        for arg in node.args.args:
            self.current_func_params.add(arg.arg)
        self.generic_visit(node)
        self.current_func_params = old_params
        self.func_depth -= 1

    def visit_AsyncFunctionDef(self, node: ast.AsyncFunctionDef):
        self.visit_FunctionDef(node)

    def visit_For(self, node: ast.For):
        self.loop_depth += 1
        loop_vars = set()
        if isinstance(node.target, ast.Name):
            loop_vars.add(node.target.id)
        elif isinstance(node.target, ast.Tuple):
            for item in node.target.elts:
                if isinstance(item, ast.Name):
                    loop_vars.add(item.id)

        self.loop_vars.append(loop_vars)
        self.generic_visit(node)
        self.loop_vars.pop()
        self.loop_depth -= 1

    def visit_While(self, node: ast.While):
        self.loop_depth += 1
        self.loop_vars.append(set())
        self.generic_visit(node)
        self.loop_vars.pop()
        self.loop_depth -= 1

    def visit_Try(self, node: ast.Try):
        self.try_depth += 1
        self.generic_visit(node)
        self.try_depth -= 1

    def visit_If(self, node: ast.If):
        current_guards = set()
        test = node.test
        if isinstance(test, ast.Name):
            current_guards.add(test.id)
        if isinstance(test, ast.Compare) and isinstance(test.left, ast.Name):
            current_guards.add(test.left.id)

        self.active_guards.update(current_guards)
        for statement in node.body:
            self.visit(statement)
        self.active_guards.difference_update(current_guards)

        for statement in node.orelse:
            self.visit(statement)

    def visit_BinOp(self, node: ast.BinOp):
        if isinstance(node.op, (ast.Div, ast.FloorDiv, ast.Mod)):
            self._analyze_division(node)
        self.generic_visit(node)

    def visit_AugAssign(self, node: ast.AugAssign):
        if isinstance(node.op, (ast.Div, ast.FloorDiv, ast.Mod)):
            fake_binop = ast.BinOp(left=node.target, op=node.op, right=node.value)
            fake_binop.lineno = node.lineno
            fake_binop.col_offset = node.col_offset
            self._analyze_division(fake_binop)
        self.generic_visit(node)

    def _analyze_division(self, node: ast.BinOp):
        row = self._blank_row()
        row["lineno"] = node.lineno
        row["expr"] = self._snippet(node)
        row["is_division"] = 1

        divisor = node.right
        value = self._get_literal_value(divisor)
        if value is not None and isinstance(value, (int, float)):
            if value == 0:
                row["divisor_is_const_zero"] = 1
            else:
                row["divisor_is_const_nonzero"] = 1

        if isinstance(divisor, ast.Name):
            name = divisor.id
            row["divisor_is_name"] = 1
            row["divisor_is_param"] = self._is_param(name)
            row["divisor_is_loop_var"] = self._is_loop_var(name)
            row["divisor_guarded"] = self._is_guarded(name)

        self.rows.append(row)

    def visit_Subscript(self, node: ast.Subscript):
        self._analyze_subscript(node)
        self.generic_visit(node)

    def _analyze_subscript(self, node: ast.Subscript):
        if isinstance(node.slice, ast.Slice):
            return

        row = self._blank_row()
        row["lineno"] = node.lineno
        row["expr"] = self._snippet(node)
        row["is_index"] = 1

        index = node.slice
        container = node.value
        value = self._get_literal_value(index)
        index_value = None

        if value is not None and isinstance(value, int):
            row["index_is_const"] = 1
            index_value = value

        if isinstance(index, ast.Name):
            name = index.id
            row["index_is_name"] = 1
            row["index_is_loop_var"] = self._is_loop_var(name)
            row["index_is_param"] = self._is_param(name)
            if self._is_guarded(name):
                row["index_guarded"] = 1
                row["index_strong_guard"] = 1

        if isinstance(container, (ast.List, ast.Tuple)):
            row["container_is_literal"] = 1
            if index_value is not None:
                length = len(container.elts)
                if index_value >= length or index_value < -length:
                    row["idx_oob_literal"] = 1

        self.rows.append(row)

    def _blank_row(self) -> Dict[str, Any]:
        return {
            "lineno": 0,
            "expr": "",
            "is_division": 0,
            "is_index": 0,
            "inside_loop": int(self.loop_depth > 0),
            "inside_function": int(self.func_depth > 0),
            "try_guard": int(self.try_depth > 0),
            "divisor_is_const_zero": 0,
            "divisor_is_const_nonzero": 0,
            "divisor_is_name": 0,
            "divisor_is_param": 0,
            "divisor_is_loop_var": 0,
            "divisor_guarded": 0,
            "index_is_const": 0,
            "index_is_name": 0,
            "index_is_loop_var": 0,
            "index_is_param": 0,
            "container_is_literal": 0,
            "idx_oob_literal": 0,
            "index_guarded": 0,
            "index_strong_guard": 0,
        }


def analyze_code(source_code: str, model_payload: dict) -> List[Dict[str, Any]]:
    model = model_payload["model"]
    features = model_payload["features"]

    try:
        tree = ast.parse(source_code)
    except SyntaxError as exc:
        raise ValueError(f"SyntaxError at line {exc.lineno}: {exc.msg}") from exc

    extractor = FeatureExtractor(source_code)
    extractor.visit(tree)
    if not extractor.rows:
        return []

    frame = pd.DataFrame(extractor.rows)
    probabilities = model.predict_proba(frame[features])[:, 1]

    results: List[Dict[str, Any]] = []
    for index, row in frame.iterrows():
        risk = float(probabilities[index])
        definite_error = False
        message = "Safe"

        if row["divisor_is_const_zero"] == 1:
            definite_error = True
            risk = 1.0
            message = "Literal zero division detected"
        elif row["idx_oob_literal"] == 1:
            definite_error = True
            risk = 1.0
            message = "Literal index out of bounds detected"
        elif risk > 0.85:
            message = "High runtime risk"
        elif risk > 0.50:
            message = "Suspicious runtime pattern"

        results.append(
            {
                "lineno": int(row["lineno"]),
                "code": row["expr"],
                "type": "Division" if row["is_division"] else "Index",
                "risk_score": risk,
                "message": message,
                "definite_error": definite_error,
            }
        )

    return results


def build_runtime_report(source_code: str, model_payload: dict) -> Tuple[Dict[str, Any], List[Dict[str, Any]]]:
    analysis = analyze_code(source_code, model_payload)

    findings: List[Dict[str, Any]] = []
    highest_risk = 0.0
    definite_error_count = 0
    suspicious_count = 0

    for item in analysis:
        risk = float(item["risk_score"])
        highest_risk = max(highest_risk, risk)

        if not item["definite_error"] and risk < 0.5:
            continue

        if item["definite_error"]:
            definite_error_count += 1
        else:
            suspicious_count += 1

        issue_code, message = _build_issue_metadata_clean(item)
        findings.append(
            {
                "analyzer": "runtime",
                "category": "runtime-risk",
                "code": issue_code,
                "message": message,
                "line": int(item["lineno"]),
                "column": 0,
                "severity": _severity_for(item),
                "riskScore": risk,
                "definiteError": bool(item["definite_error"]),
            }
        )

    summary = {
        "totalFindings": len(findings),
        "definiteErrorCount": definite_error_count,
        "suspiciousCount": suspicious_count,
        "highestRiskScore": round(highest_risk, 4),
        "runtimeRiskScore": int(round(highest_risk * 100)),
    }

    return summary, findings


def _severity_for(item: Dict[str, Any]) -> str:
    if item["definite_error"] or float(item["risk_score"]) >= 0.85:
        return "error"
    return "warning"


def _build_issue_metadata_clean(item: Dict[str, Any]) -> Tuple[str, str]:
    snippet = item["code"]
    if item["definite_error"] and item["type"] == "Division":
        return "RR001", f"Kesin sifira bolme riski: `{snippet}`"
    if item["definite_error"] and item["type"] == "Index":
        return "RR002", f"Kesin dizi siniri asimi riski: `{snippet}`"
    if item["type"] == "Division":
        return "RR101", f"Olasi sifira bolme riski: `{snippet}`"
    return "RR102", f"Olasi indeks erisim riski: `{snippet}`"


def _build_issue_metadata(item: Dict[str, Any]) -> Tuple[str, str]:
    snippet = item["code"]
    if item["definite_error"] and item["type"] == "Division":
        return "RR001", f"Kesin sıfıra bölme riski: `{snippet}`"
    if item["definite_error"] and item["type"] == "Index":
        return "RR002", f"Kesin dizi sınırı aşımı riski: `{snippet}`"
    if item["type"] == "Division":
        return "RR101", f"Olası sıfıra bölme riski: `{snippet}`"
    return "RR102", f"Olası indeks erişim riski: `{snippet}`"
