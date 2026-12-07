import adminCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/admin.css?inline'
import writerCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/writer-applications.css?inline'
import authCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/auth.css?inline'
import { usePageStyles } from '../usePageStyles'

export function useWriterApplicationStyles(): void {
  usePageStyles(`${authCss}\n${adminCss}\n${writerCss}`)
}
