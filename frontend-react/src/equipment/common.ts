import equipmentCss from '../../../backend-dotnet/sleeptracker/sleeptracker/wwwroot/css/pages/equipment.css?inline'
import { usePageStyles } from '../usePageStyles'

export function useEquipmentStyles(): void {
  usePageStyles(equipmentCss)
}
