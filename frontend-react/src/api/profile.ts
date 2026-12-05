import { apiFetch } from './apiFetch'

export interface Profile {
  email: string
  dateOfBirth: string | null
  timezone: string | null
  targetSleepHours: number | null
  goal: string | null
  preferredLanguage: 'fr' | 'en' | 'es'
}

export interface ProfilePageData {
  profile: Profile
  needsPersonalProfile: boolean
  timeZones: Array<{ id: string; label: string }>
  sleepHours: number[]
  defaultTimeZone: string
  defaultSleepHours: number
  maxGoalLength: number
}

export interface UpdateProfile {
  dateOfBirth: string | null
  timezone: string
  targetSleepHours: number | null
  goal: string
  preferredLanguage: 'fr' | 'en' | 'es'
}

const endpoint = '/api/account/profile'

export function getProfile(): Promise<ProfilePageData> {
  return apiFetch<ProfilePageData>(endpoint)
}

export function saveProfile(profile: UpdateProfile): Promise<void> {
  return apiFetch<void>(endpoint, { method: 'PUT', body: JSON.stringify(profile) })
}
