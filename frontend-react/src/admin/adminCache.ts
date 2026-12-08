// src/admin/adminCache.ts — réexporte le cache mémoire partagé pour l'administration.
export {
  clearScreenCache as clearAdminCache,
  deleteScreenCache as deleteAdminCache,
  readScreenCache as readAdminCache,
  writeScreenCache as writeAdminCache,
} from '../shell/screenCache'
