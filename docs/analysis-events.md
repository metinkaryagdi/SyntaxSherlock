# Analysis Event Contract

## Exchanges
- `code.events`
  - `code.submitted`
- `analysis.events`
  - `lint.completed`
  - `lint.failed`
  - `runtime.completed`
  - `runtime.failed`
  - `runtime.skipped`
  - `analysis.completed`

## Analyzer Event Shape
```json
{
  "submissionId": "string",
  "language": "python",
  "analyzer": "lint|runtime",
  "status": "completed|failed|skipped",
  "summary": {},
  "issues": [],
  "calculatedAt": "2026-03-27T12:00:00Z"
}
```

## Unified Issue Shape
```json
{
  "analyzer": "lint|runtime",
  "category": "lint|runtime-risk",
  "code": "string",
  "message": "string",
  "line": 1,
  "column": 1,
  "severity": "info|warning|error",
  "riskScore": 0.93,
  "definiteError": true
}
```

## Final Analysis Event Shape
```json
{
  "submissionId": "string",
  "language": "python",
  "analysisStatus": "completed|partial|failed",
  "lintStatus": "completed|failed|skipped|pending",
  "runtimeStatus": "completed|failed|skipped|pending",
  "lintSummary": {
    "errorCount": 0,
    "warningCount": 0,
    "infoCount": 1,
    "issueCount": 1,
    "fileCount": 1,
    "lintScore": 100
  },
  "runtimeSummary": {
    "totalFindings": 0,
    "definiteErrorCount": 0,
    "suspiciousCount": 0,
    "highestRiskScore": 0.0,
    "runtimeRiskScore": 0
  },
  "issues": [],
  "calculatedAt": "2026-03-27T12:00:00Z"
}
```
