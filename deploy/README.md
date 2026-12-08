# Déploiement continu sur un VPS (Docker Compose)

```
Internet → Caddy (HTTPS, Let's Encrypt) → app :8080 (Razor /, React /app/, API, SignalR /hubs) → SQL Server Express
```

Chaque push sur `main` (et chaque pipeline de MR de la branche `deploiement-vps`) : tests (`dotnet_build`) → bundle de migrations (`migrations_bundle`) → `deploy_vps` : copie des sources sur le VPS, **construction de l'image sur le VPS** (aucun registre ni Docker-in-Docker requis), migrations, redémarrage, contrôle `/health`, retour à l'image précédente si `/health` échoue.

| Fichier | Rôle |
|---|---|
| `docker-compose.prod.yml` | SQL Server, app, Caddy, volumes persistants (base, clés, PDF, certificats) |
| `Caddyfile` | HTTPS automatique et proxy vers l'app |
| `deploy.sh` | Exécuté sur le VPS par la CI |
| `gitlab-ci-deploy.yml` | Job `deploy_vps`, inclus depuis `.gitlab-ci.yml` |
| `env.example`, `app.env.example` | Modèles des secrets, à remplir **sur le serveur seulement** |

## Liste de contrôle (≈ 2 h)

### 1. VPS (20 min)
- [ ] Ubuntu 24.04 **x86-64**, 4 Go de RAM minimum (8 Go confortable), 40 Go de disque
- [ ] Docker : `curl -fsSL https://get.docker.com | sh`
- [ ] Utilisateur de déploiement :
      `sudo adduser --disabled-password deploy && sudo usermod -aG docker deploy`
      `sudo mkdir -p /opt/sleeptracker && sudo chown deploy:deploy /opt/sleeptracker`
- [ ] Pare-feu : `sudo ufw allow OpenSSH && sudo ufw allow 80 && sudo ufw allow 443 && sudo ufw enable`
- [ ] Domaine : enregistrement A vers l'IP, **ou** `<IP>.sslip.io` sans rien configurer

### 2. Accès de la CI (10 min)
- [ ] Sur votre Mac : `ssh-keygen -t ed25519 -f ~/gitlab_deploy -N ""`
- [ ] Clé publique dans `/home/deploy/.ssh/authorized_keys` sur le VPS
- [ ] GitLab › Settings › CI/CD › Variables (toutes *Protected*) :
      `DEPLOY_HOST`, `DEPLOY_USER=deploy`, `DEPLOY_DOMAIN`,
      `SSH_PRIVATE_KEY` (type **File**, contenu de `~/gitlab_deploy`),
      `SSH_KNOWN_HOSTS` (sortie de `ssh-keyscan -t ed25519 <IP>`)
- [ ] Ne **pas** définir `DEPLOY_DB_CONNECTION_STRING`

### 3. Secrets sur le serveur (10 min)
- [ ] `/opt/sleeptracker/.env` d'après `env.example` (`DOMAIN`, `SQLSERVER_PASSWORD`), `chmod 600`
- [ ] `/opt/sleeptracker/app.env` d'après `app.env.example` (peut rester vide au premier déploiement), `chmod 600`

### 4. Pipeline (20 à 30 min, dont le premier build)
- [ ] Dans `.gitlab-ci.yml`, ajouter sous `include:` : `- local: deploy/gitlab-ci-deploy.yml`
- [ ] Fusionner dans `main` → pipeline vert jusqu'à `deploy_vps`

### 5. Vérification — React d'abord (20 min)
- [ ] `https://<DOMAIN>/health` → `Healthy`
- [ ] `https://<DOMAIN>/app/` : inscription, connexion, retour sur `/app/callback`, rafraîchissement d'une page profonde
- [ ] Saisie d'une nuit, tableau de bord, messagerie SignalR (deux navigateurs)
- [ ] `https://<DOMAIN>/` : connexion Razor et une page protégée
- [ ] Redéployer (nouveau commit) : on reste connecté (clés persistantes)

### 6. Services externes (si le temps le permet)
- [ ] Stripe test : webhook vers `https://<DOMAIN>/payments/stripe/webhook`, puis `Stripe__SecretKey` et `Stripe__WebhookSecret` dans `app.env`, puis `docker compose -f docker-compose.prod.yml up -d app`
- [ ] Devise locale : changer le fuseau horaire du profil (ex. Europe/Paris), puis ouvrir Crédits : prix approximatif en EUR (taux BCE via `api.frankfurter.dev`, accès sortant requis) et Checkout Stripe en EUR. Un VPN ne change rien
- [ ] SMTP dans `app.env`, essai de « mot de passe oublié »
- [ ] Ollama sur le Mac via Tailscale (`OLLAMA_HOST=0.0.0.0` sur le Mac, Tailscale sur les deux machines), `Reports__Ai__*` dans `app.env`

## Dépannage rapide

| Symptôme | Piste |
|---|---|
| Build de l'image tué (*Killed*, code 137) sur le VPS | Mémoire insuffisante : ajouter un fichier d'échange de 2 Go sur le VPS |
| `deploy_vps` : *Permission denied (publickey)* | Clé publique absente de `authorized_keys`, ou `SSH_PRIVATE_KEY` pas de type File |
| Certificat refusé | Ports 80/443 fermés, ou DNS pas encore propagé : `docker compose -f docker-compose.prod.yml logs caddy` |
| `/health` 503 | Migrations : relire la sortie de `deploy.sh` ; base : `logs sqlserver` |
| Boucle de connexion React | `DOMAIN` ≠ adresse réellement utilisée (`IdentityServer__ReactOrigins__0` en dépend) |

Commandes utiles sur le VPS (`cd /opt/sleeptracker`) : `docker compose -f docker-compose.prod.yml ps`, `… logs -f app`, retour manuel : `APP_IMAGE=<ancienne image> sh deploy.sh`.
