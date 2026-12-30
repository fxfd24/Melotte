# Atleyra Linux · передача работы

**Цель** — воспроизвести на Ubuntu [43 функции](../PARITY.md) Atleyra 2.3.0 без новых возможностей и редизайна. Ветка `linux/ubuntu-parity` предназначена для PR в `linux/first-window`. В `main` репозитория `fxfd24/Melotte` уже есть ранний порт JohnSili и выпущена предварительная версия. Сюда перенесены имена, канал обновлений и упаковка из `9c679dd`. В корне целевой ветки остаётся Orbit 2.2.1. При последующем переносе в `main` сверяй [правила совместимости](https://github.com/fxfd24/Melotte/blob/9c679dd3a3ceb3b9ea2d8842f97c5e248c713ed9/shared/CONTRACTS.md). Выпуском занимается fxfd24, условия вклада вынесены в отдельную ветку `docs/port-terms`.

## Как продолжить

1. Начни с `git status -sb`. Сохрани незакоммиченные правки. Прочитай [инструкции проекта](../../AGENTS.md), [концепцию](../../CONCEPT.md), [продукт](../../PRODUCT.md), [дизайн](../../DESIGN.md), [безопасность](../../SECURITY.md), [инструкции Linux](../AGENTS.md) и [сценарии](../../shared/scenarios.json).
2. Из `linux/` запусти `tests/build-pair.sh`. Файлы `target/test/Atleyra` и `target/test/Atleyra-Lite` предназначены для локальной приёмки. Сборка и проверки описаны в [README](../README.md). `tests/check.sh` прогоняет обе конфигурации и изолированные сценарии.
3. Сверяй наблюдаемое поведение со столбцом Windows в таблице. Код и тесты меняй только в `linux/`. Для каждой правки проверяй успешное действие и остановку. Используй вымышленные данные.

## Карта исходников

| Сценарий | Куда смотреть |
| --- | --- |
| Островок, чат, настройки | `core/src/{layout,settings,mini,coach}.rs`, `client/src/{desktop,profile}.rs`, `client/src/atleyra.slint`, `client/src/app/{window,events,chat,settings}.rs` |
| Диалог и модели | `core/src/{dialogue,stream,markup,skills}.rs`, `client/src/{brain,catalog,runtime,voice,transfer}.rs` |
| Виджеты | `client/src/app/widgets.rs`, `client/src/{tray,media,system,weather,notices,shelf}.rs` |
| Действия | `core/src/{task,permit,planner}.rs`, `client/src/{flight,target,access,apps}.rs`, `client/src/app/{tasks,dialogs}.rs` |
| Эфир | `core/src/shield.rs`, `client/src/{capture,ocr}.rs` и `client/src/app/shield.rs` |
| Установка и обновление | `client/src/{install,update}.rs`, `client/src/app/packages.rs` |

## Что проверено

Сборки запускаются в Xvfb и вложенном XWayland. В отдельном GNOME Shell 46 проверены AppIndicator и приватное уведомление. Временные профили прошли переход с исходных Orbit 2.2.1 и Atleyra 2.3.0. Сеть понадобилась для проверки прогноза, манифеста обновления и загрузки тестовых весов. Локальная генерация с SmolLM 2 на CPU и Vulkan и диктовка синтезированной фразы через Vosk проверены в изолированной сети. Обе редакции показали первый кадр без анимаций. Скрипт `tests/gnome-wayland.sh` проверяет перемещение и открытие островка во вложенном GNOME 46. Скрипт `tests/orca.sh` проверяет переходы фокуса и озвучивание на виртуальном выходе PulseAudio. Модуль захвата окон OBS 30 получил кадр с масками и заглушку на вымышленном примере.

## Следующая приёмка

Собери результаты [ручных проверок](PR.md) на GNOME с реальными мониторами. Проверь разборчивость речи Orca, трей, плеер, выбранную владельцем модель, диктовку и вывод в OBS на вымышленном окне. Проверки в виртуальной среде остаются имитациями. В XWayland операции с чужим окном отключены. Для сквозного перехода с 2.3.0 нужен следующий подписанный выпуск. Без отдельного запроса не отправляй ветки, не открывай PR и не публикуй выпуск.
