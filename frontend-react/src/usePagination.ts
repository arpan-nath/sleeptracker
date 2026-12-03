import { useState } from 'react'

export function usePagination(total: number, pageSize: number) {
  const [requestedPage, setPage] = useState(1)
  const pageCount = Math.max(1, Math.ceil(total / pageSize))
  const page = Math.min(requestedPage, pageCount)
  if (page !== requestedPage) setPage(page)
  const offset = (page - 1) * pageSize

  return { page, pageCount, offset, setPage }
}
