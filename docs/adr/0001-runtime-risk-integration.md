# ADR 0001: Runtime Risk Integration

## Status
Accepted

## Context
`SyntaxSherlock` şu an yüklenen kodu lint edip sonuçları ayrı bir rapor modeline yazıyor. `mak` klasöründeki AST + ML tabanlı runtime risk analizi ürün dışında bağımsız duruyor.

Sistemin hedefi:
- yüklenen kod için lint ve olası runtime risklerini birlikte raporlamak
- upload akışını bloklamadan asenkron çalışmak
- Python dışı dosyalarda sistemi bekletmeden kontrollü `skipped` durumu üretmek

## Decision
- Runtime inference `src/RuntimeRiskWorker` adıyla yeni bir Python worker içine alınacak.
- Lint ve runtime sonuçlarını birleştirmek için `src/AnalysisAggregator` adında yeni bir .NET worker eklenecek.
- Analyzer sonuçları `analysis.events` exchange’i üzerinden normalize edilmiş olaylar olarak yayınlanacak.
- `Report.Api` doğrudan analyzer event’lerini değil yalnızca `analysis.completed` event’ini okuyacak.
- Report veri modeli lint’e özel yapıdan genel analiz read model’ine çevrilecek.

## Consequences
- Servis sayısı artacak ama sorumluluk sınırları netleşecek.
- `MetricsWorker` geçiş sürecinde yaşamaya devam edecek, ancak `Report.Api` için veri kaynağı olmayacak.
- `mak` frontend ürün mimarisine alınmayacak; yalnızca model inference çekirdeği taşınacak.
