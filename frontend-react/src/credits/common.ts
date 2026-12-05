import creditsCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/credits.css?inline'
import { usePageStyles } from '../usePageStyles'

export function useCreditsStyles(): void {
  usePageStyles(creditsCss)
}
