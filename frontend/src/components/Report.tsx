import React, { useEffect, useState } from 'react'
import {
  FiAlertCircle,
  FiAlertTriangle,
  FiAward,
  FiBarChart,
  FiCheck,
  FiCheckCircle,
  FiChevronRight,
  FiClock,
  FiCopy,
  FiInfo,
  FiMapPin,
  FiMinus,
  FiPlay,
  FiRefreshCw,
  FiSettings,
  FiStar,
  FiThumbsUp,
  FiTrendingDown,
  FiTrendingUp,
  FiX,
  FiXCircle,
  FiZap
} from 'react-icons/fi'
import CircularProgressBar from './CircularProgressBar'
import CodeComparison from './CodeComparison'
import ReportService, { DetailedReport, Issue } from '@/services/ReportService'
import TurkishCodeAnalyzer from '@/services/TurkishCodeAnalyzer'
import './Report.css'

interface ReportProps {
  submissionId: string
  onBackToUpload?: () => void
}

const Report: React.FC<ReportProps> = ({ submissionId, onBackToUpload }) => {
  const [report, setReport] = useState<DetailedReport | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [selectedIssue, setSelectedIssue] = useState<Issue | null>(null)
  const [showCodeComparison, setShowCodeComparison] = useState(false)
  const [viewMode, setViewMode] = useState<'all' | 'sequential'>('all')
  const [currentIssueIndex, setCurrentIssueIndex] = useState(0)

  useEffect(() => {
    void fetchReport()
  }, [submissionId])

  const fetchReport = async () => {
    try {
      setLoading(true)
      setError(null)
      const reportData = await ReportService.pollForReport(submissionId)
      setReport(reportData)
      setCurrentIssueIndex(0)
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Rapor alinirken hata olustu')
    } finally {
      setLoading(false)
    }
  }

  const handleIssueClick = (issue: Issue) => {
    if (viewMode === 'all') {
      setSelectedIssue(issue)
      setShowCodeComparison(true)
    }
  }

  const handleViewModeChange = (mode: 'all' | 'sequential') => {
    setViewMode(mode)
    setCurrentIssueIndex(0)
  }

  const handleCloseComparison = () => {
    setShowCodeComparison(false)
    setSelectedIssue(null)
  }

  const handleNextIssue = () => {
    if (report && currentIssueIndex < report.issues.length - 1) {
      setCurrentIssueIndex((index) => index + 1)
    }
  }

  const handlePrevIssue = () => {
    if (currentIssueIndex > 0) {
      setCurrentIssueIndex((index) => index - 1)
    }
  }

  const formatCodeWithLineNumbers = (code: string, startLine: number = 1) => {
    const lines = code.split('\n')
    return lines.map((line, index) => (
      <div key={index} className="code-line">
        <span className="line-number">{startLine + index}</span>
        <span className="line-content">{line || ' '}</span>
      </div>
    ))
  }

  const getSeverityIcon = (severity: string) => {
    switch (severity) {
      case 'error':
        return <FiAlertCircle />
      case 'warning':
        return <FiAlertTriangle />
      default:
        return <FiInfo />
    }
  }

  const getScoreColor = (score: number) => {
    if (score >= 80) return '#10b981'
    if (score >= 60) return '#3b82f6'
    if (score >= 40) return '#f59e0b'
    return '#ef4444'
  }

  const getGradeColor = (grade: string) => {
    if (grade.startsWith('A')) return '#10b981'
    if (grade.startsWith('B')) return '#3b82f6'
    if (grade.startsWith('C')) return '#f59e0b'
    if (grade.startsWith('D')) return '#f97316'
    return '#ef4444'
  }

  const getGradeIcon = (grade: string) => {
    if (grade.startsWith('A')) return <FiStar className="grade-icon excellent" />
    if (grade.startsWith('B')) return <FiAward className="grade-icon good" />
    if (grade.startsWith('C')) return <FiTrendingUp className="grade-icon average" />
    if (grade.startsWith('D')) return <FiTrendingDown className="grade-icon poor" />
    if (grade.startsWith('F')) return <FiXCircle className="grade-icon critical" />
    return <FiMinus className="grade-icon default" />
  }

  const getEvaluationIcon = (evaluation: string) => {
    const translated = TurkishCodeAnalyzer.getEvaluationTurkish(evaluation)

    if (translated.includes('Mukemmel') || translated.includes('Mükemmel') || translated.includes('Cok iyi') || translated.includes('Çok iyi')) {
      return <FiCheckCircle className="evaluation-icon excellent" />
    }
    if (translated.includes('Iyi') || translated.includes('İyi') || translated.includes('Yeterli')) {
      return <FiThumbsUp className="evaluation-icon good" />
    }
    if (translated.includes('Iyilestirme') || translated.includes('İyileştirme') || translated.includes('Orta')) {
      return <FiClock className="evaluation-icon warning" />
    }
    if (translated.includes('Kotu') || translated.includes('Kötü')) {
      return <FiAlertTriangle className="evaluation-icon poor" />
    }
    if (translated.includes('Kritik')) {
      return <FiXCircle className="evaluation-icon critical" />
    }
    return <FiInfo className="evaluation-icon default" />
  }

  const getStatusLabel = (status: string) => {
    switch (status) {
      case 'completed':
        return 'Tamamlandi'
      case 'partial':
        return 'Kismi'
      case 'failed':
        return 'Basarisiz'
      case 'skipped':
        return 'Atlandi'
      default:
        return 'Isleniyor'
    }
  }

  const getAnalyzerLabel = (analyzer: string) => {
    if (analyzer === 'runtime') {
      return 'Runtime'
    }

    return 'Lint'
  }

  const toRiskPercent = (riskScore?: number | null) =>
    riskScore == null ? null : Math.round(riskScore * 100)

  if (loading) {
    return (
      <div className="report-container loading-container">
        <div className="loading-screen">
          <div className="loading-animation">
            <div className="loading-circle"></div>
            <div className="loading-text">Kod analizi yapiliyor...</div>
            <div className="loading-subtitle">Lint ve runtime bulgulari toplanıyor</div>
          </div>
        </div>
      </div>
    )
  }

  if (error) {
    return (
      <div className="report-container error-container">
        <div className="error-screen">
          <div className="error-icon">
            <FiAlertTriangle />
          </div>
          <h2>Hata olustu</h2>
          <p>{error}</p>
          <button onClick={() => void fetchReport()} className="retry-button">
            <FiRefreshCw />
            Tekrar dene
          </button>
        </div>
      </div>
    )
  }

  if (!report) {
    return null
  }

  const lintScore = report.summary.lint.score ?? parseInt(report.summary.codeQuality.split('/')[0] || '0', 10)
  const displayIssues =
    viewMode === 'all'
      ? report.issues
      : report.issues.length === 0
        ? []
        : [report.issues[currentIssueIndex]]

  return (
    <div className="report-container">
      <div className="main-content">
        <div className="sidebar">
          <div className="sidebar-header">
            <h2 className="sidebar-title">Sonuclar</h2>
          </div>

          <div className="score-section">
            <div className="score-main">
              <div className="score-circle-container">
                <CircularProgressBar
                  percentage={lintScore}
                  color={getScoreColor(lintScore)}
                  trackColor="rgba(255, 255, 255, 0.1)"
                  text={`${lintScore}/100`}
                  showPercentage={false}
                  textStyle={{
                    fontSize: '14px',
                    fontWeight: '700',
                    color: '#ffffff',
                    textShadow: '0 2px 4px rgba(0, 0, 0, 0.3)'
                  }}
                  size={12}
                  radius={48}
                />
              </div>

              <div className="score-details">
                <div className="grade-display">
                  <span className="grade-icon-wrapper">{getGradeIcon(report.summary.grade)}</span>
                  <span className="grade-letter" style={{ color: getGradeColor(report.summary.grade) }}>
                    {TurkishCodeAnalyzer.getGradeTurkish(report.summary.grade)}
                  </span>
                  <span className="grade-text">({report.summary.grade})</span>
                </div>

                <div className="evaluation-text">
                  <span className="evaluation-icon-wrapper">{getEvaluationIcon(report.summary.evaluation)}</span>
                  <span className="evaluation-text-content">
                    {TurkishCodeAnalyzer.getEvaluationTurkish(report.summary.evaluation)}
                  </span>
                </div>

                <div className="summary-note">
                  <span className={`status-badge ${report.analysisStatus}`}>Genel: {getStatusLabel(report.analysisStatus)}</span>
                  <span className={`status-badge ${report.summary.runtime.status}`}>
                    Runtime: {getStatusLabel(report.summary.runtime.status)}
                  </span>
                </div>
              </div>
            </div>
          </div>

          <div className="stats-section">
            <h3 className="stats-title">Istatistikler</h3>
            <div className="stats-list">
              <div className="stat-item error-item">
                <div className="stat-icon error">
                  <FiAlertCircle />
                </div>
                <div className="stat-info">
                  <div className="stat-label">Lint hatalari</div>
                  <div className="stat-number">{report.summary.lint.errorCount}</div>
                </div>
                <div className="stat-percentage">Skor {report.summary.lint.score}</div>
              </div>

              <div className="stat-item warning-item">
                <div className="stat-icon warning">
                  <FiAlertTriangle />
                </div>
                <div className="stat-info">
                  <div className="stat-label">Lint uyarilari</div>
                  <div className="stat-number">{report.summary.lint.warningCount}</div>
                </div>
                <div className="stat-percentage">{report.summary.lint.status}</div>
              </div>

              <div className="stat-item runtime-item">
                <div className="stat-icon info">
                  <FiZap />
                </div>
                <div className="stat-info">
                  <div className="stat-label">Runtime riskleri</div>
                  <div className="stat-number">{report.summary.runtime.findingCount}</div>
                </div>
                <div className="stat-percentage">Risk {report.summary.runtime.runtimeRiskScore}</div>
              </div>

              <div className="stat-item total-item">
                <div className="stat-icon total">
                  <FiBarChart />
                </div>
                <div className="stat-info">
                  <div className="stat-label">Toplam bulgu</div>
                  <div className="stat-number">{report.summary.totalIssues}</div>
                </div>
                <div className="stat-percentage">{getStatusLabel(report.summary.overall.status)}</div>
              </div>
            </div>
          </div>

          <div className="stats-section">
            <h3 className="stats-title">Runtime Ozeti</h3>
            <div className="stats-list">
              <div className="stat-item runtime-item">
                <div className="stat-icon error">
                  <FiAlertCircle />
                </div>
                <div className="stat-info">
                  <div className="stat-label">Kesin hata</div>
                  <div className="stat-number">{report.summary.runtime.definiteErrorCount}</div>
                </div>
                <div className="stat-percentage">RR</div>
              </div>

              <div className="stat-item runtime-item">
                <div className="stat-icon warning">
                  <FiAlertTriangle />
                </div>
                <div className="stat-info">
                  <div className="stat-label">Supheli risk</div>
                  <div className="stat-number">{report.summary.runtime.suspiciousCount}</div>
                </div>
                <div className="stat-percentage">
                  %{Math.round((report.summary.runtime.highestRiskScore || 0) * 100)}
                </div>
              </div>
            </div>
          </div>

          <div className="view-controls-section">
            <h3 className="controls-title">Gorunum</h3>
            <div className="view-controls">
              <button
                className={`view-btn ${viewMode === 'all' ? 'active' : ''}`}
                onClick={() => handleViewModeChange('all')}
              >
                <div className="btn-icon">
                  <FiCopy />
                </div>
                <span>Tumu</span>
              </button>
              <button
                className={`view-btn ${viewMode === 'sequential' ? 'active' : ''}`}
                onClick={() => handleViewModeChange('sequential')}
                disabled={report.issues.length === 0}
              >
                <div className="btn-icon">
                  <FiPlay />
                </div>
                <span>Sirayla</span>
              </button>
            </div>
          </div>
        </div>

        <div className="content-area">
          <div className="content-header">
            <h2 className="content-title">
              <FiAlertCircle className="title-icon" />
              Bulgular
            </h2>

            <div className="header-actions">
              {viewMode === 'sequential' && report.issues.length > 0 && (
                <div className="navigation-bar">
                  <button className="nav-button prev" onClick={handlePrevIssue} disabled={currentIssueIndex === 0}>
                    <span>&larr;</span>
                    <span>Onceki</span>
                  </button>
                  <div className="issue-counter">
                    <span className="current">{currentIssueIndex + 1}</span>
                    <span className="separator">/</span>
                    <span className="total">{report.issues.length}</span>
                  </div>
                  <button
                    className="nav-button next"
                    onClick={handleNextIssue}
                    disabled={currentIssueIndex === report.issues.length - 1}
                  >
                    <span>Sonraki</span>
                    <span>&rarr;</span>
                  </button>
                </div>
              )}

              {onBackToUpload && (
                <button className="new-analysis-btn" onClick={onBackToUpload} title="Yeni analiz baslat">
                  <FiZap />
                  <span>Yeni analiz</span>
                </button>
              )}
            </div>
          </div>

          <div className={`issues-list ${viewMode === 'all' ? 'grid-view' : 'sequential-view'}`}>
            {displayIssues.length === 0 && (
              <div className="empty-state">
                <FiCheckCircle />
                <h3>Sorun tespit edilmedi</h3>
                <p>Lint ve runtime analizleri tamamlandi. Kod temiz gorunuyor.</p>
              </div>
            )}

            {displayIssues.map((issue, index) => {
              const riskPercent = toRiskPercent(issue.riskScore)

              return (
                <div key={`${issue.analyzer}-${issue.code}-${issue.line}-${index}`} className={viewMode === 'sequential' ? 'issue-item sequential-item' : 'issue-item'}>
                  {viewMode === 'all' ? (
                    <div
                      className={`issue-card ${selectedIssue === issue ? 'selected' : ''}`}
                      onClick={() => handleIssueClick(issue)}
                    >
                      <div className="issue-header">
                        <div className="issue-severity">
                          <span className={`severity-icon ${issue.severity}`}>{getSeverityIcon(issue.severity)}</span>
                          <span className="severity-text">{TurkishCodeAnalyzer.getSeverityTurkish(issue.severity)}</span>
                        </div>
                        <div className="issue-code">{issue.code}</div>
                        <div className="issue-location">
                          <div className="location-icon">
                            <FiMapPin />
                          </div>
                          <span>
                            Satir {issue.line}:{issue.column}
                          </span>
                        </div>
                      </div>

                      <div className="issue-meta-row">
                        <span className={`issue-analyzer ${issue.analyzer}`}>{getAnalyzerLabel(issue.analyzer)}</span>
                        {riskPercent != null && <span className="issue-risk">Risk %{riskPercent}</span>}
                        {issue.definiteError && <span className="issue-risk definite">Kesin hata</span>}
                      </div>

                      <div className="issue-message">{issue.turkishExplanation || issue.message}</div>

                      <div className="issue-action">
                        <span className="action-button">
                          <span>Detaylari gor</span>
                          <FiChevronRight />
                        </span>
                      </div>
                    </div>
                  ) : (
                    <div className="sequential-issue">
                      <div className="sequential-header">
                        <div className="sequential-severity">
                          <span className={`severity-icon ${issue.severity}`}>{getSeverityIcon(issue.severity)}</span>
                          <span className="severity-text">{TurkishCodeAnalyzer.getSeverityTurkish(issue.severity)}</span>
                          <span className="issue-code">{issue.code}</span>
                          <span className={`issue-analyzer ${issue.analyzer}`}>{getAnalyzerLabel(issue.analyzer)}</span>
                          {riskPercent != null && <span className="issue-risk">Risk %{riskPercent}</span>}
                          {issue.definiteError && <span className="issue-risk definite">Kesin hata</span>}
                          <span className="issue-location">
                            <div className="location-icon">
                              <FiMapPin />
                            </div>
                            <span>
                              Satir {issue.line}:{issue.column}
                            </span>
                          </span>
                        </div>
                      </div>

                      <div className="sequential-content">
                        <div className="content-section">
                          <h4>
                            <div className="content-icon">
                              <FiZap />
                            </div>
                            Aciklama
                          </h4>
                          <p>{issue.turkishExplanation || issue.message}</p>
                        </div>

                        <div className="content-section">
                          <h4>
                            <div className="content-icon">
                              <FiChevronRight />
                            </div>
                            Kod karsilastirmasi
                          </h4>
                          <div className="sequential-code-comparison">
                            <div className="sequential-code-card bad-code-card">
                              <div className="sequential-code-header">
                                <div className="sequential-code-status bad">
                                  <span className="sequential-status-icon">
                                    <FiX />
                                  </span>
                                  <span>Yanlis kod</span>
                                </div>
                                <div className="sequential-code-location">Satir {issue.line}</div>
                              </div>
                              <div className="sequential-code-content">
                                <pre className="sequential-code-block">
                                  <code>{formatCodeWithLineNumbers(issue.badExample || '', issue.line)}</code>
                                </pre>
                              </div>
                            </div>

                            <div className="sequential-comparison-arrow">
                              <svg width="24" height="24" viewBox="0 0 24 24" fill="none">
                                <path
                                  d="M13 7L18 12L13 17M6 12H18"
                                  stroke="currentColor"
                                  strokeWidth="2"
                                  strokeLinecap="round"
                                  strokeLinejoin="round"
                                />
                              </svg>
                            </div>

                            <div className="sequential-code-card good-code-card">
                              <div className="sequential-code-header">
                                <div className="sequential-code-status good">
                                  <span className="sequential-status-icon">
                                    <FiCheck />
                                  </span>
                                  <span>Dogru kod</span>
                                </div>
                                <div className="sequential-code-location">Duzeltilmis</div>
                              </div>
                              <div className="sequential-code-content">
                                <pre className="sequential-code-block">
                                  <code>{formatCodeWithLineNumbers(issue.goodExample || '', 1)}</code>
                                </pre>
                              </div>
                            </div>
                          </div>
                        </div>

                        <div className="content-section">
                          <h4>
                            <div className="content-icon">
                              <FiSettings />
                            </div>
                            Cozum
                          </h4>
                          <div className="solution-content">
                            <p>{issue.fixSuggestion}</p>
                          </div>
                        </div>
                      </div>
                    </div>
                  )}
                </div>
              )
            })}
          </div>
        </div>
      </div>

      {showCodeComparison && selectedIssue && <CodeComparison issue={selectedIssue as any} onClose={handleCloseComparison} />}
    </div>
  )
}

export default Report
