import TimedNotice from '../forms/TimedNotice'
import { usePageStyles } from '../usePageStyles'
import css from './admin-notice.css?inline'

type Props = { text: string; tone?: 'success' | 'warning' | 'danger'; occurrence?: string | number; temporary?: boolean }

export default function AdminNotice({ tone = 'success', ...props }: Props) {
  usePageStyles(css)
  return <TimedNotice {...props} className={`st-admin-notice st-admin-notice--${tone}`} />
}
