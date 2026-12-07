import { apiFetch } from './apiFetch'
import type { AuditEntry } from './admin'
export interface AdminUser { id: string; email: string; status: number; roles: string[] }
export interface UserPage { users: AdminUser[]; search: string; page: number; pageCount: number; total: number; roles: string[]; statuses: string[]; canCreate: boolean }
export interface UserDetail { user: AdminUser; canChangeStatus: boolean; editableRoles: string[]; self: boolean; privilegedRoles: string[]; creditBalance: number; reportCount: number; recentCreditTransactions: Array<{ id: number; type: number; amount: number; balance: number; createdAt: string }>; recentReports: Array<{ id: number; dateRangeStart: string; dateRangeEnd: string; createdAt: string }>; recentAudit: AuditEntry[] }
export interface RoleAction { role: string; assigned: boolean; confirmation?: string }
export interface RoleConfirmation { token: string; role: string; assigned: boolean; self: boolean; user: AdminUser }
export interface ChangeResult { message: string; reauthenticate: boolean }
export interface CreationOptions { allowedRoles: string[]; timeZones: Array<{ id: string; label: string }>; sleepHours: number[]; defaultTimezone: string; defaultSleepHours: number; maxGoalLength: number }
export interface NewAccount { email: string; password: string; confirmPassword: string; dateOfBirth: string | null; timezone: string; targetSleepHours: number | null; goal: string; preferredLanguage: string }
const endpoint = '/api/admin/users'
const userUrl = (id: string) => `${endpoint}/${encodeURIComponent(id)}`
export const getAdminUsers = (search: string) => apiFetch<UserPage>(endpoint + search)
export const getAdminUser = (id: string) => apiFetch<UserDetail>(userUrl(id))
export const getCreationOptions = () => apiFetch<CreationOptions>(endpoint + '/creation')
export const createAdminAccount = (account: NewAccount, roles: string[]) => apiFetch<{ id: string }>(endpoint, { method: 'POST', body: JSON.stringify({ account, roles }) })
export const changeUserStatus = (id: string, suspended: boolean) => apiFetch<ChangeResult>(userUrl(id) + '/status', { method: 'POST', body: JSON.stringify({ suspended }) })
export const prepareUserRole = (id: string, action: RoleAction) => apiFetch<RoleConfirmation>(userUrl(id) + '/role-confirmation', { method: 'POST', body: JSON.stringify(action) })
export const changeUserRole = (id: string, action: RoleAction) => apiFetch<ChangeResult>(userUrl(id) + '/role', { method: 'POST', body: JSON.stringify(action) })
