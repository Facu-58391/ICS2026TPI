# Despliegue en Ubuntu + PostgreSQL

Arquitectura del despliegue:

```
Internet ──► nginx :443 ──┬──► /            archivos estaticos (build de Vite)
                          └──► /api/        proxy a Kestrel en 127.0.0.1:5000
                                                    │
                                                    ▼
                                            PostgreSQL :5432 (localhost)
```

La API escucha **solo en loopback**. Lo unico expuesto a internet es nginx.
Frontend y API comparten origen, asi que **no interviene CORS**.

---

## 1. Requerimientos del servidor

### Software

| Componente | Version | Por que |
|---|---|---|
| Ubuntu Server | 22.04 o 24.04 LTS | Ambas tienen soporte de .NET en los repos de Microsoft |
| ASP.NET Core Runtime | **8.0** | Los proyectos son `net8.0`. Alcanza el runtime, **no hace falta el SDK** |
| PostgreSQL | 14 o superior | Npgsql 8 soporta desde 12; 14+ recomendado. Ya lo tenes instalado |
| nginx | 1.18+ | Reverse proxy + servidor estatico |
| certbot | cualquiera | Certificado TLS de Let's Encrypt |
| systemd | incluido | Supervision del servicio |

Node.js **no hace falta en el servidor** si compilas el frontend en tu maquina o
en CI y subis solo la carpeta `dist/`. Es lo recomendado: evita instalar el
toolchain de Node en produccion.

### Recursos

| Recurso | Minimo | Recomendado |
|---|---|---|
| CPU | 1 vCPU | 2 vCPU |
| RAM | 1 GB + 1 GB de swap | 2 GB |
| Disco | 10 GB | 20 GB |

Reparto aproximado de RAM: Kestrel 150–250 MB, PostgreSQL 150–300 MB con la
configuracion por defecto, nginx ~20 MB, sistema ~200 MB. Con 1 GB entra pero
sin margen; si vas a 1 GB, configura swap.

En disco: runtime de ASP.NET ~120 MB, la app publicada ~50 MB, el build del
frontend ~2 MB. El resto es crecimiento de la base y logs de journald.

### Red

| Puerto | Exposicion |
|---|---|
| 80, 443 | Abiertos a internet (80 solo para redirigir y renovar certificados) |
| 5432 | **Solo localhost.** No abrir en el firewall |
| 5000 | Solo loopback. No abrir |

```bash
sudo ufw allow OpenSSH && sudo ufw allow 'Nginx Full' && sudo ufw enable
```

### Base de datos

La app corre `Database.Migrate()` al arrancar, asi que el usuario de la base
**necesita permisos de DDL** (crear tablas e indices). Lo mas simple es que sea
el dueño de la base.

Zona horaria del servidor: **UTC**. Las fechas se guardan como
`timestamp with time zone` y la app siempre escribe en UTC.

```bash
sudo timedatectl set-timezone UTC
```

---

## 2. Preparar el servidor

```bash
sudo apt update && sudo apt install -y aspnetcore-runtime-8.0 nginx certbot python3-certbot-nginx
```

Si `aspnetcore-runtime-8.0` no aparece, agrega el repositorio de Microsoft:

```bash
wget https://packages.microsoft.com/config/ubuntu/24.04/packages-microsoft-prod.deb -O /tmp/ms.deb && sudo dpkg -i /tmp/ms.deb && sudo apt update
```

Usuario de sistema sin login para correr la app:

```bash
sudo useradd --system --no-create-home --shell /usr/sbin/nologin dsw2025tpi
```

Base de datos y usuario:

```bash
sudo -u postgres psql -c "CREATE USER dsw2025tpi WITH PASSWORD 'PONER_UNA_PASSWORD_FUERTE';"
```

```bash
sudo -u postgres psql -c "CREATE DATABASE dsw2025tpi OWNER dsw2025tpi;"
```

---

## 3. Compilar (en tu maquina, no en el servidor)

API:

```bash
dotnet publish backend/Dsw2025Tpi.Api/Dsw2025Tpi.Api.csproj -c Release -o publish/api
```

Frontend:

```bash
cd frontend && npm ci && npm run build
```

El build toma `frontend/.env.production`, que define `VITE_BACKEND_URL=/` para
que axios pegue al mismo origen.

Subir ambos:

```bash
rsync -av --delete publish/api/ usuario@servidor:/tmp/api/ && rsync -av --delete frontend/dist/ usuario@servidor:/tmp/frontend/
```

```bash
sudo mkdir -p /var/www/dsw2025tpi && sudo rsync -av --delete /tmp/api/ /var/www/dsw2025tpi/api/ && sudo rsync -av --delete /tmp/frontend/ /var/www/dsw2025tpi/frontend/
```

```bash
sudo chown -R dsw2025tpi:dsw2025tpi /var/www/dsw2025tpi/api && sudo chown -R www-data:www-data /var/www/dsw2025tpi/frontend
```

---

## 4. Secretos

```bash
sudo mkdir -p /etc/dsw2025tpi && sudo cp deploy/api.env.example /etc/dsw2025tpi/api.env
```

Editar `/etc/dsw2025tpi/api.env` con la password real de la base y una clave JWT
nueva. Generar la clave con:

```bash
openssl rand -base64 48
```

**No reutilices la clave JWT de desarrollo**: esta commiteada en el repositorio,
cualquiera que lo clone puede firmar tokens validos.

```bash
sudo chown root:dsw2025tpi /etc/dsw2025tpi/api.env && sudo chmod 640 /etc/dsw2025tpi/api.env
```

---

## 5. Servicio

```bash
sudo cp deploy/dsw2025tpi-api.service /etc/systemd/system/ && sudo systemctl daemon-reload && sudo systemctl enable --now dsw2025tpi-api
```

Al primer arranque la app aplica las migraciones de los dos `DbContext` y carga
los datos de `Sources/*.json`. Verificar:

```bash
sudo systemctl status dsw2025tpi-api && curl -s localhost:5000/healthcheck
```

Logs:

```bash
sudo journalctl -u dsw2025tpi-api -f
```

---

## 6. nginx y TLS

Certificado primero (`certonly` no reescribe la configuracion):

```bash
sudo certbot certonly --nginx -d tu-dominio.com
```

Instalar el sitio (editando antes `tu-dominio.com` en el archivo):

```bash
sudo cp deploy/nginx-dsw2025tpi.conf /etc/nginx/sites-available/dsw2025tpi && sudo ln -sf /etc/nginx/sites-available/dsw2025tpi /etc/nginx/sites-enabled/ && sudo rm -f /etc/nginx/sites-enabled/default
```

```bash
sudo nginx -t && sudo systemctl reload nginx
```

La renovacion del certificado la maneja sola el timer `certbot.timer`.

---

## 7. Actualizaciones posteriores

```bash
sudo systemctl stop dsw2025tpi-api && sudo rsync -av --delete /tmp/api/ /var/www/dsw2025tpi/api/ && sudo chown -R dsw2025tpi:dsw2025tpi /var/www/dsw2025tpi/api && sudo systemctl start dsw2025tpi-api
```

Las migraciones nuevas se aplican solas al arrancar. Antes de una actualizacion
con cambios de esquema, hace backup:

```bash
sudo -u postgres pg_dump dsw2025tpi > ~/dsw2025tpi-$(date +%F).sql
```

---

## Notas

- **Fin de soporte de .NET 8: 10/11/2026.** Todos los paquetes de ASP.NET Core
  y EF Core estan clavados en 8.0.30 para que coincidan con el runtime. El
  proximo salto natural es .NET 10 (LTS), no .NET 9, que es STS y ya salio de
  soporte en mayo de 2026.
- **Migraciones automaticas al arrancar.** Comodo, pero si algun dia corres mas
  de una instancia, dos arranques simultaneos pueden pisarse. Con una sola
  instancia no es un problema.
- **`__EFMigrationsHistory` compartida.** Los dos `DbContext` escriben en la
  misma tabla de historial. Funciona, pero confunde a `dotnet ef migrations list`.
- **Sin endpoints DELETE.** `Orders.CustomerId` es `NOT NULL` pero su FK esta
  declarada `ON DELETE SET NULL`; si algun dia se agrega el borrado de clientes,
  va a fallar. Ver el detalle en el historial de la rama `migration`.
