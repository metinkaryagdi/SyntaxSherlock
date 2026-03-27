import axios from 'axios'
import TurkishCodeAnalyzer from './TurkishCodeAnalyzer'

const API_BASE_URL = 'http://localhost:5000/api'

export type IssueSeverity = 'error' | 'warning' | 'info' | 'convention' | 'naming'
export type AnalysisStatus = 'processing' | 'completed' | 'partial' | 'failed'
export type AnalyzerKind = 'lint' | 'runtime'

export interface ReportSummary {
  submissionId: string
  language: string
  overallStatus: AnalysisStatus
  lintScore: number
  runtimeRiskScore: number
  overallScore?: number | null
  errors: number
  warnings: number
  infos: number
  calculatedAt: string
}

export interface Issue {
  analyzer: AnalyzerKind
  category: string
  code: string
  message: string
  line: number
  column: number
  severity: IssueSeverity
  riskScore?: number | null
  definiteError?: boolean | null
  turkishExplanation?: string
  badExample?: string
  goodExample?: string
  fixSuggestion?: string
  actualCode?: string
}

export interface DetailedReport {
  submissionId: string
  language: string
  analysisStatus: AnalysisStatus
  calculatedAt: string
  fileContent?: string
  summary: {
    errors: number
    warnings: number
    infos: number
    totalIssues: number
    codeQuality: string
    grade: string
    evaluation: string
    lint: {
      status: string
      score: number
      errorCount: number
      warningCount: number
      infoCount: number
      issueCount: number
      fileCount: number
    }
    runtime: {
      status: string
      runtimeRiskScore: number
      highestRiskScore: number
      findingCount: number
      definiteErrorCount: number
      suspiciousCount: number
    }
    overall: {
      status: string
      score?: number | null
    }
  }
  issues: Issue[]
}

export class ReportService {
  static async getAllReports(): Promise<ReportSummary[]> {
    const response = await axios.get(`${API_BASE_URL}/Reports`)
    return response.data
  }

  static async getReportById(submissionId: string): Promise<DetailedReport> {
    const response = await axios.get(`${API_BASE_URL}/Reports/${submissionId}`)
    const report = response.data as DetailedReport

    const translatedIssues = (report.issues ?? []).map((issue: Issue) => {
      const details = TurkishCodeAnalyzer.getIssueDetails(issue.code)
      const lines = report.fileContent?.split('\n') ?? []
      const actualCode =
        issue.line > 0 && issue.line <= lines.length
          ? lines[issue.line - 1] || 'Satir bulunamadi'
          : 'Kod satiri bulunamadi'

      return {
        ...issue,
        severity: issue.severity || TurkishCodeAnalyzer.classifySeverity(issue.code),
        turkishExplanation: details.turkishExplanation || issue.message,
        badExample: details.badExample || 'Ornek kod bulunamadi',
        goodExample: details.goodExample || 'Duzeltilmis kod bulunamadi',
        fixSuggestion: details.fixSuggestion || 'Kodu kontrol edin',
        actualCode
      }
    })

    return {
      ...report,
      issues: translatedIssues
    }
  }

  static async pollForReport(
    submissionId: string,
    maxAttempts: number = 45,
    pollIntervalMs: number = 2000
  ): Promise<DetailedReport> {
    for (let attempt = 1; attempt <= maxAttempts; attempt += 1) {
      try {
        const report = await this.getReportById(submissionId)
        if (report.analysisStatus !== 'processing') {
          return report
        }
      } catch (error) {
        if (!axios.isAxiosError(error) || error.response?.status !== 404) {
          if (attempt === maxAttempts) {
            throw error
          }
        } else if (attempt === maxAttempts) {
          throw new Error('Rapor hazirlanirken zaman asimi olustu')
        }
      }

      await new Promise((resolve) => setTimeout(resolve, pollIntervalMs))
    }

    throw new Error('Rapor alinamadi')
  }
}

export default ReportService
