import reportsCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/reports.css?inline'
import feedbackCss from './report-feedback.css?inline'
import { usePageStyles } from '../usePageStyles'

export function useReportStyles(): void {
  usePageStyles(reportsCss + feedbackCss)
}
