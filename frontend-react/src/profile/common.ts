import accountCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/account.css?inline'
import authCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/auth.css?inline'
import { usePageStyles } from '../usePageStyles'

export function useProfileStyles(): void {
  usePageStyles(`${authCss}\n${accountCss}`)
}
