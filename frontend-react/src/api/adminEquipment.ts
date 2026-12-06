import { apiFetch } from './apiFetch'
export interface EquipmentInput { name: string; description: string; imageUrl: string; affiliateUrl: string; categoryId: number | null; displayOrder: number | null }
export interface AdminProduct extends Omit<EquipmentInput, 'imageUrl' | 'categoryId' | 'displayOrder'> { id: number; imageUrl: string | null; categoryId: number; displayOrder: number; categoryName: string; affiliateClickCount: number }
export interface Category { id: number; name: string }
export interface EquipmentPage { items: AdminProduct[]; categories: Category[]; page: number; pageCount: number; total: number }
const endpoint = '/api/admin/equipment'
export const getAdminEquipment = (query: string) => apiFetch<EquipmentPage>(endpoint + query)
export const getAdminProduct = (id: number) => apiFetch<AdminProduct>(`${endpoint}/${id}`)
export const getAdminCategories = () => apiFetch<Category[]>(endpoint + '/categories')
export const saveAdminProduct = (id: number | null, input: EquipmentInput) => apiFetch<void>(id === null ? endpoint : `${endpoint}/${id}`, { method: id === null ? 'POST' : 'PUT', body: JSON.stringify(input) })
export const deleteAdminProduct = (id: number) => apiFetch<void>(`${endpoint}/${id}`, { method: 'DELETE' })
