# Linux

## Структура

- `core/` — состояние диалога, разбор OM01, настройки и тесты сценариев. Не добавляй сюда окна, системные вызовы и зависимости от ОС.
- `client/` — Slint, X11/XWayland, профиль XDG. Не храни переписку в файле настроек.
- `tests/` — измерение процесса и проверка в виртуальном X11. Не запускай команды синтетического ввода на рабочем дисплее.
- `PARITY.md` и `docs/adr/` — статусы и решения.

## Команды из linux/

```bash
cargo run --locked
cargo run --locked -- --tray
cargo fmt --check
cargo clippy --locked --all-targets -- -D warnings
cargo test --locked
tests/x11-smoke.sh
cargo build --locked
python3 tests/idle.py
```
