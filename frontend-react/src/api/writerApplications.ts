import { apiFetch } from './apiFetch'

export interface WriterApplicationMine {
  status: 'Pending' | 'Accepted' | 'Rejected'
  submittedAt: string
  rejectionReason: string | null
}

export interface WriterApplicationEligibility {
  count: number
  remaining: number
  reapplyAt: string | null
  blocker: 'Forbidden' | 'AlreadyWriter' | 'AlreadySubmitted' | 'LimitReached' | 'ReapplyTooSoon' | null
  max: number
}

export interface WriterApplicationPage {
  isWriter: boolean
  maxCvSizeMb: number
  application: WriterApplicationMine | null
  eligibility: WriterApplicationEligibility
}

const endpoint = '/api/writer-applications'

export function getWriterApplication(): Promise<WriterApplicationPage> {
  return apiFetch<WriterApplicationPage>(endpoint)
}

export function submitWriterApplication(motivation: string, cv: File): Promise<void> {
  const form = new FormData()
  form.append('motivation', motivation)
  form.append('cv', cv)
  return apiFetch<void>(endpoint, { method: 'POST', body: form })
}
