// src/forms/icons.tsx — icônes des écrans de saisie : SVG en ligne, 20 px, stroke="currentColor", comme les vues Razor.
import type { ReactNode } from 'react'

const icon = (children: ReactNode) => (
  <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
       strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{children}</svg>
)

export const CalendarIcon = () => icon(<><rect x="3" y="4" width="18" height="18" rx="2" /><path d="M16 2v4M8 2v4M3 10h18" /></>)
export const MoonIcon = () => icon(<path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" />)
export const ChartIcon = () => icon(<><path d="M3 3v18h18" /><path d="M7 15l4-4 3 3 5-6" /></>)
export const EditIcon = () => icon(<><path d="M12 20h9" /><path d="M16.5 3.5a2.12 2.12 0 0 1 3 3L7 19l-4 1 1-4Z" /></>)
export const TrashIcon = () => icon(<><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></>)
