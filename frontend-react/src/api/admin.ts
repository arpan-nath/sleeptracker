// src/api/admin.ts — accueil de l'administration React (issue #86) : Controllers/Api/Admin/AdminOverviewApiController.cs.
import { apiFetch } from './apiFetch'

/** Ligne du journal d'audit, avec les libellés déjà localisés par le serveur (AdminAuditFormatter). */
export interface AuditEntry {
  id: number
  createdAt: string
  action: string
  actionLabel: string
  /** Nom de l'énumération AuditCategory (couleur de la pastille) */
  category: string
  categoryLabel: string
  importance: string
  performedByUserId: string | null
  performedByEmail: string | null
  affectedUserId: string | null
  affectedUserEmail: string | null
  /** Action « suppression de compte » : auteur ou compte affiché « Compte supprimé » */
  deletedAccount: boolean
  details: string
  ipAddress: string | null
}

export interface AdminOverview {
  registrations: number | null
  generatedReports: number | null
  soldCredits: number | null
  queues: {
    suspendedAccounts: number | null
    pendingArticles: number | null
    publishedArticles: number | null
    pendingWriterApplications: number | null
    equipmentCount: number | null
  } | null
  canViewAudit: boolean
  recentAudit: AuditEntry[]
  hasManualTestData: boolean
}

/** StatisticsPeriod et StatisticsComparisonMode, dans l'ordre des énumérations C# (valeurs JSON numériques). */
export const statisticsPeriods = ['Day', 'Week', 'Month', 'Year'] as const
export type StatisticsPeriod = (typeof statisticsPeriods)[number]
export const comparisonModes = ['None', 'Previous', 'Custom'] as const
export type ComparisonMode = (typeof comparisonModes)[number]

export interface StatisticsPoint {
  start: string
  registrations: number | null
  reports: number | null
  credits: number | null
  activeAccounts: number | null
  articleViews: number | null
  activityMeasured: boolean
}

export interface MetricComparison {
  label: string
  current: number | null
  previous: number | null
  currentComplete: boolean
  previousComplete: boolean
  difference: number | null
  currentDailyAverage: number | null
  previousDailyAverage: number | null
  dailyAverageDifference: number | null
  percentChange: number | null
}

export interface AdminStatistics {
  from: string
  to: string
  period: number
  collectionStartedAt: string | null
  points: StatisticsPoint[]
  activeAccounts: number | null
  articles: Array<{ articleId: number; title: string | null; views: number }>
  access: { accounts: boolean; reports: boolean; credits: boolean; articles: boolean; hasPeriodStatistics: boolean }
  comparison: { previousFrom: string; previousTo: string; metrics: MetricComparison[] } | null
  comparisonMode: number
  observedMetrics: MetricComparison[] | null
}

export interface StatisticsQuery {
  from: string
  to: string
  period: StatisticsPeriod
  comparisonMode: ComparisonMode
  referenceFrom: string
  referenceTo: string
}

export const getAdminOverview = () => apiFetch<AdminOverview>('/api/admin/overview')

/** Champs vides omis : le serveur prend alors sa période par défaut (30 derniers jours). */
export function getAdminStatistics(query: Partial<StatisticsQuery>): Promise<AdminStatistics> {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(query)) if (value) params.set(key, value)
  return apiFetch<AdminStatistics>(`/api/admin/statistics?${params}`)
}
