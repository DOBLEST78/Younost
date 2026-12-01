# Развёртывание сайта «Юность»

## Структура для сдачи

Каталог [screenshots/](screenshots/) содержит реальные снимки практической №19. История SEO, показатели Lighthouse и подписи к исходным снимкам приведены в [общем аудите](../docs/audit/README.md).

```text
рабочая папка/
├── yunost-website/
│   ├── Dockerfile
│   ├── src/
│   └── deploy/
│       ├── screenshots/
│       └── README.md
└── yunost-website-deploy/
    ├── nginx/
    │   └── nginx.conf
    ├── docker-compose.yml
    ├── .gitignore
    └── certs/
```

Обе папки должны находиться на одном уровне. `docker-compose.yml` отдельного каталога берёт контекст сборки из `../yunost-website` и использует `Dockerfile` из корня основного проекта. Исходники ASP.NET Core находятся в `../yunost-website/src/`. Compose монтирует настройку Nginx из своего `nginx/`. Корневой Compose и его действующие профили в основном репозитории сохранены для обычного запуска сайта.

### Запуск из отдельного каталога

Откройте терминал в `yunost-website-deploy`. Подготовьте приватный `.env` по шаблону [deploy/.env.example](.env.example) основного проекта. Для этого стека требуются только настройки Supabase. Укажите `SUPABASE_SECRET_FILE` как путь к отдельному файлу с ключом вне репозитория. Существующий `.env` можно передать через `--env-file ../yunost-website/.env`, если путь к ключу в нём абсолютный.

Поместите доверенный сертификат `yunost.localhost.pem` и ключ `yunost.localhost-key.pem` в локальный каталог `certs/`. Оба файла исключены из Git.

```powershell
docker compose --env-file ../yunost-website/.env config --quiet
docker compose --env-file ../yunost-website/.env up -d --build
docker compose --env-file ../yunost-website/.env exec -T nginx nginx -t
docker compose --env-file ../yunost-website/.env ps
curl.exe -fsSI http://yunost.localhost/
curl.exe --ssl-no-revoke -fsS https://yunost.localhost/api/health
```

При собственном `.env` из каталога запуска аргумент `--env-file ../yunost-website/.env` можно опустить. Стек публикует порты 80 и 443 только на `127.0.0.1`. Nginx перенаправляет HTTP на HTTPS. Порты можно переопределить через `YUNOST_DEPLOY_HTTP_PORT` и `YUNOST_DEPLOY_HTTPS_PORT`. При конфликте подсетей задайте вместе `YUNOST_DEPLOY_SUBNET` и `YUNOST_DEPLOY_PROXY_IP`.

Соседний Compose и корневой локальный профиль используют одно имя проекта `yunost` и один том `yunost_session_keys`. Выберите один профиль для запуска и обновлений на стандартных портах. Чтобы запустить второй экземпляр одновременно, задайте отдельное имя проекта через `-p`, свободные порты и отдельную подсеть с адресом прокси.

### Результаты проверки

Повторные проверки действующей конфигурации от 1 декабря 2026 года приведены в [журнале работы](../PROGRESS.md).

20 ноября 2026 года в тестовом стеке отдельного каталога прошли `docker compose config --quiet`, сборка и запуск, `nginx -t`. HTTP на порту 8080 вернул 301 на HTTPS-порт 8443. Главная и `/api/health` через HTTPS вернули 200. В том прогоне с портами 8080 и 8443 использовалось отдельное окружение с пустым тестовым ключом, поэтому ответ содержит `accountsEnabled: false`. Тестовые контейнеры после съёмки остановлены. Основной сайт до и после проверки вернул 200 и `accountsEnabled: true`. SHA-256 его корневого `compose.yaml` после проверки совпал с исходным.

Доказательства: [Compose и HTTP-ответы](screenshots/teacher-compose.png), [главная отдельного стека](screenshots/teacher-site.png), [ответ API в браузере](screenshots/teacher-health.png), [текстовый вывод](../docs/audit/history/november-20/teacher-deploy-checks.txt).

## Действующие профили основного проекта

| Профиль | Compose | Прокси | Образ приложения |
| --- | --- | --- | --- |
| Локальный | [compose/local.yaml](compose/local.yaml) | [Nginx](host/nginx.local.conf), HTTPS на `yunost.localhost` | Собирается из корня проекта |
| Публичный | [compose/production.yaml](compose/production.yaml) | [Caddy](host/Caddyfile), HTTPS для подтверждённого домена | Загружается из GHCR |

Команды ниже выполняются из корня репозитория. Для корневых файлов совместимости с `include` используйте Docker Compose 2.20.3 или новее. На сервере достаточно Docker Engine с Compose и каталога `deploy/` из выбранной ревизии. Для локальной сборки нужна полная рабочая копия. [Документация Docker Compose по include](https://docs.docker.com/compose/how-tos/multiple-compose-files/include/)

## Окружение

Используйте [пример окружения](.env.example) как шаблон для своего файла. На этой машине локальные команды используют существующий корневой `.env`. На сервере храните отдельный `.env.production` с доступом только у оператора.

| Переменная | Значение |
| --- | --- |
| `SUPABASE_URL` | Project URL нужного проекта Supabase |
| `SUPABASE_PUBLISHABLE_KEY` | Publishable key этого проекта |
| `SUPABASE_SECRET_FILE` | Абсолютный путь на машине с Docker к отдельному файлу с одним ключом Supabase |
| `SITE_DOMAIN` | Только для публичного профиля. Подтверждённое имя хоста без схемы, порта и пути |
| `YUNOST_IMAGE` | Для публичного профиля. По умолчанию `ghcr.io/doblest78/younost:latest`. Для управляемых обновлений задавайте тег полного SHA коммита или digest |

Файл ключа храните за пределами репозитория и контекста сборки. Compose монтирует его только для чтения в сервис `web`. На Linux обеспечьте чтение файла пользователем приложения в контейнере (UID 1654 в текущем образе) с учётом отображения UID в Docker.

Оба профиля рассчитаны на уже подготовленный проект Supabase со схемой из `supabase/` и публичными материалами сайта в Storage. Ключи Supabase, локальные сертификаты и приватные файлы окружения передавайте отдельно по защищённому каналу.

## Локальный запуск

На новом компьютере подготовьте доверенный локальный сертификат и ключ для `yunost.localhost`. Nginx ожидает их в `deploy/certs/yunost.localhost.pem` и `deploy/certs/yunost.localhost-key.pem`. Для новой установки можно использовать mkcert. Существующие локальные файлы подходят без переноса. Nginx публикует HTTP и HTTPS только на `127.0.0.1`.

```powershell
docker compose --env-file .env -f deploy/compose/local.yaml config --quiet
docker compose --env-file .env -f deploy/compose/local.yaml up -d --build
docker compose --env-file .env -f deploy/compose/local.yaml exec -T nginx nginx -t
docker compose --env-file .env -f deploy/compose/local.yaml ps
curl.exe -fsSI http://yunost.localhost/
curl.exe --ssl-no-revoke -fsS https://yunost.localhost/api/health
```

Из корня также работает `docker compose up -d --build` через корневой файл совместимости. Откройте `https://yunost.localhost` в браузере. HTTP должен перенаправлять на HTTPS, а API должен вернуть `200`. Параметр Windows curl `--ssl-no-revoke` применим к локальному сертификату без проверки отзыва. Проверки имени и цепочки сертификата продолжают действовать.

Для обновления локальной сборки повторите `up -d --build` и проверку через HTTPS. Тот же проект Compose `yunost` продолжит использовать существующий том `yunost_session_keys`.

## Демонстрация XML на локальном стенде

Для локального профиля из корня проекта можно включить параметр `YUNOST_SITEMAP_PREVIEW=true` в оболочке перед запуском. Если порты 80 и 443 уже обслуживает соседний стек, проверяйте демонстрацию в отдельном проекте Compose со свободными loopback-портами и отдельной подсетью. В конфигурации сервиса `web` установите `Seo__EnableSitemapPreview=true`.

Откройте `/sitemap-preview.xml` через HTTPS. XML показывает единственный адрес `https://yunost.localhost/` и отдаётся с заголовком `X-Robots-Tag: noindex, nofollow`. Обычная локальная карта `/sitemap.xml` возвращает 404, главная сохраняет HTTP `noindex`, а `robots.txt` не объявляет карту. [Скриншот демонстрации](../docs/audit/screenshots/sitemap-preview.png)

При заданном публичном `Seo:PublicOrigin` демонстрационный адрес отключён. Публичные `robots.txt`, canonical и `/sitemap.xml` используют один и тот же HTTPS-origin. Hash-маршруты и закрытые страницы в карту не входят.

## Публичный запуск

На целевом сервере направьте DNS-записи подтверждённого домена на хост и откройте входящие TCP-порты 80 и 443. Если есть AAAA-запись, она должна вести на доступный IPv6-адрес этого же сервера. Caddy обслуживает HTTPS, перенаправляет HTTP и сохраняет сертификаты в томах `caddy_data` и `caddy_config`. Сохраняйте эти тома и `session_keys` при обновлениях. [Документация Caddy по автоматическому HTTPS](https://caddyserver.com/docs/automatic-https)

Если пакет GHCR приватный, войдите на сервере с учётными данными, которым выдан доступ на чтение пакета. Используйте `docker login ghcr.io --username "$GHCR_USER" --password-stdin` и передайте токен по стандартному вводу из защищённого хранилища. При публичном пакете вход для скачивания не нужен. [Документация GitHub по Container Registry](https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-container-registry)

```sh
docker compose --env-file .env.production -f deploy/compose/production.yaml config --quiet
docker compose --env-file .env.production -f deploy/compose/production.yaml pull
docker compose --env-file .env.production -f deploy/compose/production.yaml up -d --no-build
docker compose --env-file .env.production -f deploy/compose/production.yaml ps
docker compose --env-file .env.production -f deploy/compose/production.yaml exec -T web test -s /run/secrets/supabase_secret
docker compose --env-file .env.production -f deploy/compose/production.yaml exec -T caddy caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile
```

Для совместимости корневой `compose.production.yaml` подключает тот же профиль. На сервере, куда перенесён только `deploy/`, используйте команды выше. Снаружи опубликуются порты Caddy, а ASP.NET Core будет доступен только внутри сети проекта.

После запуска задайте `SITE_DOMAIN` в оболочке тем же подтверждённым именем, которое указали в файле окружения, и выполните проверки с обычной валидацией TLS.

```sh
curl -fsSI "http://${SITE_DOMAIN}/"
curl -fsSI "https://${SITE_DOMAIN}/"
curl -fsS "https://${SITE_DOMAIN}/api/health"
curl -fsS -o /dev/null "https://${SITE_DOMAIN}/assets/images/logo.webp"
curl -fsS "https://${SITE_DOMAIN}/robots.txt"
curl -fsS "https://${SITE_DOMAIN}/sitemap.xml"
```

Проверьте также canonical и Open Graph в HTML главной. `/api/health` подтверждает доступность приложения и наличие конфигурации Supabase. Запрос публичного изображения отдельно подтверждает чтение из Storage.

## Обновление и откат

1. Зафиксируйте текущий тег или digest образа и ревизию файлов `deploy/`. Сохраните закрытые файлы окружения и резервные копии необходимых данных отдельно.
2. После успешной сборки на GitHub обновите `YUNOST_IMAGE` в файле окружения сервера на выбранный тег SHA или digest. Выполните `pull`, затем `up -d --no-build` и проверки HTTPS, API и Storage.
3. Для отката верните прежний тег или digest и совместимую ревизию `deploy/`, затем повторите `pull`, `up -d --no-build` и проверки. Не удаляйте тома. Изменения схемы Supabase требуют отдельной процедуры обновления и отката.

## Прокси и GitHub Actions

Nginx и Caddy получают стабильный адрес внутри своей сети. Одна и та же переменная в каждом профиле задаёт IPv4 прокси и единственный доверенный адрес ASP.NET Core. При конфликте с VPN или другой Docker-сетью переопределите в файле окружения одновременно подсеть и соответствующий IP прокси из этой подсети. Локальные переменные начинаются с `YUNOST_LOCAL_`, публичные — с `YUNOST_PUBLIC_`.

Workflow [.github/workflows/build.yml](../.github/workflows/build.yml) проверяет сборку приложения, тесты и Docker-образ при push и pull request. После успешных проверок push в `main` запускает публикацию в `ghcr.io/doblest78/younost` для Linux amd64 и arm64. Создаются теги `latest` и полного SHA. Право `packages: write` получает задача публикации. При существующем приватном пакете проверьте, что репозиторию разрешена публикация в этот пакет. [Настройка публикации GitHub Packages](https://docs.github.com/en/packages/managing-github-packages-using-github-actions-workflows/publishing-and-installing-a-package-with-github-actions)
