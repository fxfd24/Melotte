# Atleyra и сторонние компоненты

© 2026 fxfd24 · Melotte / Atleyra

[Сборки для Windows и Ubuntu](https://github.com/fxfd24/Melotte/releases/latest) доступны бесплатно. В этом репозитории пока нет общей лицензии на изменение и распространение исходного кода Atleyra. Открытый доступ на GitHub регулируют также [условия GitHub](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service#d-user-generated-content). Условия сторонних компонентов относятся к соответствующим компонентам.

## Что входит в загрузку

В приложении есть интерфейс Atleyra, [Aylbi Mini и корпус фраз](models/README.md) для коротких команд. Клиент Windows использует установленные в Windows .NET Framework 4.8, WPF и системные API. Для распознавания текста в окне нужен подходящий [языковой пакет OCR Windows](https://learn.microsoft.com/en-us/uwp/api/windows.media.ocr.ocrengine). В Atleyra нет весов Blink и нет обращения к этому сервису.

Страница телефона включает [@noble/ciphers 2.5.0](https://github.com/paulmillr/noble-ciphers/tree/2.5.0) под MIT. © 2022 Paul Miller, © 2016 Thomas Pornin. Текст лицензии сохранён в начале `phone/cipher.js` и поставляется вместе с её кодом. Для сборки используется `phone/vendor.mjs` с проверкой версии и целостности пакетов. Встроенные [иллюстрации](themes/ARTWORK.md) подготовлены для проекта с помощью ImageGen.

## Ubuntu

Клиент на Rust для Linux разработал [JohnSili](https://github.com/JohnSili). Интерфейс создан с помощью [Slint](https://slint.dev/) на условиях [Slint Royalty-Free License 2.0](https://slint.dev/legal/royalty-free/2.0/).

[![Made with Slint](https://fxfd24.github.io/Melotte/assets/MadeWithSlint-logo-whitebg.png)](https://slint.dev/)

Версии зависимостей зафиксированы в [linux/Cargo.lock](https://github.com/fxfd24/Melotte/blob/main/linux/Cargo.lock). Названия, версии, ссылки, лицензии и доступные тексты уведомлений собраны в `NOTICES.txt` внутри архива и в [Atleyra-Linux-Notices.txt](https://github.com/fxfd24/Melotte/releases/latest/download/Atleyra-Linux-Notices.txt). Для системных служб и дополнительных загрузок действуют собственные условия.

## Что можно подключить

| Компонент | Источник и условия |
| --- | --- |
| Локальный движок | [llama.cpp b13368 для Windows x64](https://github.com/ggml-org/llama.cpp/releases/tag/b13368) от авторов ggml, [MIT](https://github.com/ggml-org/llama.cpp/blob/b13368/LICENSE). Состав архивов и хеши зафиксированы в [runtimes.json](models/runtimes.json). Для LLVM OpenMP см. также [Apache 2.0 с исключениями LLVM](https://github.com/llvm/llvm-project/blob/main/openmp/LICENSE.TXT) и файл `LICENSE-LLVM-OpenMP` из поставки движка |
| Модели для чата и действий | [Каталог](models/catalog.json) содержит идентификатор репозитория Hugging Face, зафиксированную ревизию, метку лицензии и контрольные суммы. Квантизации предоставляют [Unsloth](https://huggingface.co/unsloth), [Qwen](https://huggingface.co/Qwen) и [bartowski](https://huggingface.co/bartowski). До скачивания открой источник модели и условия исходных весов. Некоторые модели имеют ограничения по назначению, распространению или коммерческому использованию. Условия одной модели не распространяются на весь каталог |
| Зрение Qwen 3.5 4B | [Проектор Unsloth](https://huggingface.co/unsloth/Qwen3.5-4B-GGUF/tree/e87f176479d0855a907a41277aca2f8ee7a09523) для [Qwen3.5-4B](https://huggingface.co/Qwen/Qwen3.5-4B). Версия и контрольная сумма указаны в [описании модуля](models/vision.json). Веса не входят в установщик |
| Внешний сервер на ПК | [Ollama](https://github.com/ollama/ollama) под [MIT](https://github.com/ollama/ollama/blob/main/LICENSE) устанавливается отдельно. Atleyra может обратиться к уже работающему локальному серверу с [Qwen 3.5 4B](https://ollama.com/library/qwen3.5:4b) |
| Речь | [Vosk API 0.3.45](https://github.com/alphacep/vosk-api/releases/tag/v0.3.45) и русская [vosk-model-small-ru-0.22](https://alphacephei.com/vosk/models) от Alpha Cephei. См. [Apache License 2.0](https://github.com/alphacep/vosk-api/blob/v0.3.45/COPYING) и карточку модели |
| Библиотеки из пакета Vosk для Windows | Для `libgcc_s_seh-1.dll` и `libstdc++-6.dll` см. [GPLv3](https://github.com/gcc-mirror/gcc/blob/master/COPYING3) и [GCC Runtime Library Exception 3.1](https://github.com/gcc-mirror/gcc/blob/master/COPYING.RUNTIME). Для `libwinpthread-1.dll` см. [уведомления mingw-w64 / winpthreads](https://github.com/mingw-w64/mingw-w64/blob/master/mingw-w64-libraries/winpthreads/COPYING) |

Голосовой пакет, движок и выбранные веса скачиваются по запросу с серверов их поставщиков. Их нет в установщике или переносной сборке. Перед распространением собственной сборки с этими компонентами проверь исходные лицензии, требования к уведомлениям и исходному коду.

## Погода

Прогноз предоставляет [Open-Meteo](https://open-meteo.com/), географические названия — [GeoNames](https://www.geonames.org/). См. [лицензию данных Open-Meteo](https://open-meteo.com/en/licence), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) и [условия GeoNames](https://www.geonames.org/export/). Atleyra округляет координаты города для запроса, округляет температуру до целого градуса и заменяет коды погоды краткими русскими подписями. Бесплатный API предназначен для некоммерческого использования и имеет [лимиты обращений](https://open-meteo.com/en/terms). Погода изначально выключена.

## Ссылки из чата

[Baku](https://anoma.ly/baku/), [Mem Reduct](https://github.com/henrypp/memreduct/releases/latest) и [OBS Studio](https://obsproject.com/) — самостоятельные проекты. Atleyra открывает в браузере выбранную ссылку. Их программы и модели в комплект не входят. Вопросы о лицензии конкретного проекта решает его правообладатель.

[Как Atleyra обрабатывает данные и как сообщить об уязвимости](SECURITY.md)
