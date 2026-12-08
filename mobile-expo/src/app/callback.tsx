// src/app/callback.tsx — retour de la page de connexion (sleeptrack://callback). L'échange du code est fait par
// AuthProvider ; cette route évite seulement l'écran « page introuvable » quand le routeur reçoit le lien.
import { Redirect } from 'expo-router'

export default function Callback() {
  return <Redirect href="/" />
}
