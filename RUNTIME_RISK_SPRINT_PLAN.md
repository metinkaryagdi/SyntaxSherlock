# Runtime Risk Integration Sprint Plan

## Summary
- Hedef dosya: `RUNTIME_RISK_SPRINT_PLAN.md` repo kökünde tutulacak.
- Kilit kararlar: yeni `AnalysisAggregator` servisi eklenecek, rapor modeli genel analiz modeline çevrilecek, geçiş kademeli yapılacak.
- `mak` klasöründen yalnızca model inference çekirdeği ve model artefaktı taşınacak; `mak` frontend ürün mimarisine alınmayacak.
- Runtime analiz v1 yalnızca Python için çalışacak; diğer diller `runtime.skipped` olarak işaretlenecek.

## Public Interfaces
- `POST /api/submissions/upload` değişmeyecek.
- `code.submitted` event’i korunacak; hem `LinterWorker` hem `RuntimeRiskWorker` bunu tüketecek.
- Yeni analyzer event’leri `analysis.events` exchange’i altında yayınlanacak: `lint.completed`, `lint.failed`, `runtime.completed`, `runtime.failed`, `runtime.skipped`, `analysis.completed`.
- `analysis.completed` payload’ı şu alanları taşıyacak: `submissionId`, `language`, `analysisStatus`, `lintSummary`, `runtimeSummary`, `issues`, `calculatedAt`.
- Rapor API response’u genişleyecek: `analysisStatus`, `summary.lint`, `summary.runtime`, birleşik `issues[]`.
- Birleşik issue modeli şu alanları taşıyacak: `analyzer`, `category`, `code`, `message`, `line`, `column`, `severity`, `riskScore?`, `definiteError?`.

## Sprint Flow

### Sprint 1: Contract Stabilization and Aggregator Skeleton
- Yeni mimari için kısa ADR ve event sözleşmesi dokümanı çıkarılacak; legacy akışın hangi noktada korunacağı yazılacak.
- `AnalysisAggregator` adında yeni .NET 9 worker oluşturulacak ve solution ile Docker Compose’a eklenecek.
- Aggregator için ayrı PostgreSQL veritabanı kullanılacak: `syntaxsherlock_analysis`.
- Aggregator `AnalysisRun` durum tablosu ile başlayacak; alanlar: `SubmissionId`, `Language`, `LintStatus`, `RuntimeStatus`, `CreatedAt`, `UpdatedAt`, `CompletedAt`.
- İlk sprintte mevcut `MetricsWorker -> Report.Api` akışı bozulmayacak; aggregator sadece state toplayacak iskelet olarak eklenecek.
- Kabul kriteri: `docker compose` ile yeni servis ayağa kalkar, `code.submitted` sonrası aggregator ilgili submission için state kaydı açar.

### Sprint 2: RuntimeRiskWorker Extraction
- `mak/backend/scanner.py`, model yükleme mantığı ve gerekli bağımlılıklar yeni `src/RuntimeRiskWorker` servisine taşınacak.
- Runtime worker Python container olarak kurulacak; model dosyası image içine alınacak ve startup sırasında preload yapılacak.
- Worker `code.submitted` event’ini dinleyecek, dosyayı storage üzerinden okuyacak ve Python değilse `runtime.skipped` yayınlayacak.
- Python dosyalarında AST + model inference çalıştırılacak; çıktı `runtime.completed` ile yayınlanacak.
- Runtime finding özeti şu alanları taşıyacak: `totalFindings`, `definiteErrorCount`, `suspiciousCount`, `highestRiskScore`, `runtimeRiskScore`.
- Her runtime finding için şu alanlar yayınlanacak: `analyzer=runtime`, `category=runtime-risk`, `code`, `message`, `line`, `column=0`, `severity`, `riskScore`, `definiteError`.
- Kabul kriteri: örnek Python dosyası için queue üzerinden runtime finding alınır; non-Python dosya queue’yu kilitlemeden `runtime.skipped` üretir.

### Sprint 3: Aggregation State Machine and Final Event
- `AnalysisAggregator`, `lint.completed`, `lint.failed`, `runtime.completed`, `runtime.failed`, `runtime.skipped` event’lerini dinleyecek.
- Aggregator her submission için iki bağımsız branch status tutacak: `pending`, `completed`, `failed`, `skipped`.
- Her iki branch terminal duruma geldiğinde tek bir `analysis.completed` event’i üretilecek.
- `overallStatus` kuralları sabitlenecek: iki branch de `completed/skipped` ise `completed`, biri `failed` biri terminal ise `partial`, ikisi de `failed` ise `failed`.
- Lint özeti mevcut `MetricsWorker` mantığına göre üretilecek; runtime özeti ayrı alanlarda korunacak.
- Bu sprintte `MetricsWorker` kaldırılmayacak; lint skor üretimi legacy akış için yaşamaya devam edecek.
- Aggregator duplicate event’lere karşı `submissionId + analyzer + terminal status` bazlı idempotent çalışacak.
- Kabul kriteri: aynı submission için lint ve runtime tamamlandığında tek `analysis.completed` event’i çıkar, duplicate message gelirse ikinci kez final rapor üretilmez.

### Sprint 4: Report API and Read Model Migration
- Report veritabanı lint’e özel modelden genel analize taşınacak.
- Yeni read model tabloları kullanılacak: `AnalysisReport` ve `AnalysisIssue`.
- `AnalysisReport` şu alanları taşıyacak: `SubmissionId`, `Language`, `OverallStatus`, `LintStatus`, `RuntimeStatus`, `LintScore`, `RuntimeRiskScore`, `OverallScore?`, `CalculatedAt`.
- `AnalysisIssue` şu alanları taşıyacak: `SubmissionId`, `Analyzer`, `Category`, `Code`, `Message`, `Line`, `Column`, `Severity`, `RiskScore`, `DefiniteError`.
- `Report.Api` artık `analysis.completed` event’ini tüketecek ve yeni read model’e yazacak.
- `GET /api/Reports/{submissionId}` response’u yeni yapıya geçecek; geçiş kolaylığı için lint summary alanlarının eski alias’ları bir sprint daha korunacak.
- `GET /api/Reports` özet listesi `overallStatus`, `lintScore`, `runtimeRiskScore`, `overallScore` alanlarını dönecek.
- Kabul kriteri: yeni rapor endpoint’i birleşik state döner, mevcut upload akışı bozulmaz, migration temiz şekilde uygulanır.

### Sprint 5: Frontend Cutover and Cleanup
- Frontend raporu iki ana blok halinde gösterecek: `Lint Bulguları` ve `Olası Runtime Riskleri`.
- `processing`, `completed`, `partial`, `failed` durumları kullanıcıya açık şekilde gösterilecek; runtime başarısız olsa bile lint sonuçları görünür olacak.
- Birleşik `issues[]` listesinde `analyzer` etiketi kullanılacak; runtime finding’lerde `riskScore` ve `definiteError` öne çıkarılacak.
- `ReportService` yeni API shape’ine geçirilecek; polling mekanizması `overallStatus` üzerinden çalışacak.
- Legacy `metrics.calculated -> Report.Api` bağı koparılacak ve eski lint-only rapor consumer’ı kaldırılacak.
- `mak` klasörü ürün runtime’ından çıkarılacak; istenirse yalnızca eğitim ve model üretim kaynağı olarak `tools/runtime-model/` benzeri pasif bir alana taşınacak.
- Kabul kriteri: kullanıcı yükleme sonrası tek raporda hem lint hem runtime sonucunu görür; eski report consumer devre dışı kaldığında sistem uçtan uca çalışmaya devam eder.

## Test Plan
- Temiz Python dosyası: lint hatası yok, runtime finding yok, `overallStatus=completed`.
- Lint hatalı ama runtime risksiz dosya: lint issue’lar gelir, runtime özeti boş kalır.
- Runtime riskli ama lint temiz dosya: runtime finding’ler gelir, lint kısmı temiz görünür.
- Hem lint hem runtime bulgusu olan dosya: birleşik issue listesi doğru sıralanır ve iki summary alanı da dolu gelir.
- Syntax hatalı Python dosyası: lint branch terminal olur, runtime branch parse edemiyorsa `runtime.failed` ya da boş finding ile kontrollü biter; aggregator raporu üretir.
- Runtime worker kapalıyken yükleme: lint sonucu görünür, `overallStatus=partial`, runtime durumu `failed`.
- Non-Python dosya: `runtime.skipped` üretilir, aggregator beklemede kalmaz.
- Duplicate RabbitMQ message: final report tek kayıt olarak kalır.
- Frontend polling: report hazır değilken bekler, hazır olduğunda birleşik response render eder.

## Assumptions and Defaults
- Runtime model eğitimi bu planın dışında kalır; eğitilmiş `.pkl` artefaktı deploy edilen worker image içinde versioned olarak tutulur.
- `RuntimeRiskWorker` Python kalır; `AnalysisAggregator` ve `Report.Api` .NET 9 kalır.
- `MetricsWorker` kısa vadede legacy lint summary üretimi için korunur; cleanup sprintinde rapor hattından çıkarılır.
- `OverallScore` v1’de zorunlu değildir; ilk üretimde `LintScore` ve `RuntimeRiskScore` ayrı gösterilir, gerekirse `OverallScore` nullable tutulur.
- Plan dosyası repo kökünde tutulur; implementasyon sırasında ayrıca ADR veya event schema dosyaları eklenebilir.
