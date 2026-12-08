import { apiFetch, optionalAuthApiFetch } from './apiFetch'

export type EquipmentCategory = { id: number; name: string }
export type EquipmentLikeStatus = { liked: boolean; likeCount: number }
export type EquipmentItem = {
  id: number
  name: string
  description: string
  imageUrl: string | null
  category: EquipmentCategory
  // Langue réelle du nom et de la description : le français de repli garde son attribut lang (#96)
  language: string
  likeCount: number
  likedByCurrentUser: boolean
}
export type EquipmentList = {
  items: EquipmentItem[]
  categories: EquipmentCategory[]
  selectedCategoryIds: number[]
}

export function getEquipment(categoryIds: number[], lang: string): Promise<EquipmentList> {
  const query = new URLSearchParams()
  categoryIds.forEach((id) => query.append('categoryIds', String(id)))
  query.set('lang', lang)
  return optionalAuthApiFetch<EquipmentList>('/api/equipment?' + query.toString(), {
    headers: { 'Accept-Language': lang },
  })
}

export function toggleEquipmentLike(id: number): Promise<EquipmentLikeStatus> {
  return apiFetch<EquipmentLikeStatus>(`/api/equipment/${id}/like`, {
    method: 'POST',
  })
}
