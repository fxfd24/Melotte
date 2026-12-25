# Linux

## Совместимость

Сверяй [имена и форматы](https://github.com/fxfd24/Melotte/blob/9c679dd3a3ceb3b9ea2d8842f97c5e248c713ed9/shared/CONTRACTS.md) и [порядок проверки](https://github.com/fxfd24/Melotte/blob/9c679dd3a3ceb3b9ea2d8842f97c5e248c713ed9/MANUAL_REVIEW.md). В интерфейсе используй Atleyra и Айлби. Сохраняй старые имена в путях XDG, атрибутах хранилища, автозапуске, заголовке `Orbit — Эфир` для OBS, пользовательских цитатах и командах.

Каталог `compat/2.3.0/` нужен для сборки на ветке с корневой версией 2.2.1. Не заменяй подписанные описания и проверяемые имена пакетов. Тестовые архивы держи в `target/packages/`.

## Структура

- `core/` — Aylbi Mini, диалоги, настройки, навыки, выбор шагов, маски и тесты. Не добавляй окна, системные вызовы и зависимости от ОС.
- `client/src/app/` — состояние интерфейса и команды. `client/src/atleyra.slint` и `client/src/ui/` — окна и компоненты. Остальные модули `client/src/` — Linux, X11, D-Bus, модели, загрузки и профиль XDG. Не храни переписку в файле настроек.
- `notifications/` — дополнительное расширение GNOME Shell 46. `PARITY.md` и `docs/` — статусы, решение о стеке, проверки и передача работы.
- `tests/` — Xvfb, вложенный XWayland и временные профили. Не запускай `tests/fixtures/` и команды синтетического ввода на рабочем дисплее. Не подключай тестовую диктовку к системному источнику звука. Не подменяй отсутствующие архивы в тестах движков и ключ в коде обновлений.
- `target/` — локальные результаты. Не коммить сборки, словари OCR, архивы движков или веса.

## Команды из linux/

```bash
cargo run --locked
cargo run --locked -- --tray
cargo fmt --all --check
cargo clippy --locked --workspace --all-targets -- -D warnings
cargo test --locked --workspace
cargo test --locked --workspace --features lite
tests/x11-smoke.sh
tests/build-pair.sh
bash tests/package.sh
tests/check.sh --gui
tests/check.sh
python3 tests/idle.py target/test/Atleyra-Lite
```
