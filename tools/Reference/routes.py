"""Link real, visible Windows buttons to synthetic stills. No system actions."""
import csv
from catalog import scenes,hints

hint_links={v[0]:'hint-'+k for k,v in hints.items()}
common={
    'История чатов':'recent','Новый чат':'chat-home','Другие подсказки':'chat-refresh',
    'Закрепить чат':'pinned','Открепить чат':'chat-home','Открыть чат с Айлби':'chat-home',
    'Вернуться к чату':'chat-home','Вернуться в чат':'chat-home','Настройки':'pref-Home',
    'Показать обзор возможностей Айлби':'tour-1','Говорить':'hint-voice',
    'Действия. Дать поручение на ПК':'task-proposal','Действия включены. Вернуться в чат':'chat-home',
    'Открыть историю чатов':'recent','Выбрать модель':'pref-Models',
    'Свернуть островок':'alone','Все настройки':'pref-Home',
    'Виджеты':'player-live','Обзор':'tour-1','Навыки':'pref-Skills','Защита эфира':'pref-Shield',
    'Плеер':'player-live','Время':'time-dial','Система':'system','Файлы':'files',
    'Предыдущий трек':'track-swap','Следующий трек':'track-swap','Музыка в свёрнутом островке':'pref-Player',
    'Секундомер':'watch-live','Обратный отсчёт':'time-dial','Сбросить':'time-dial',
    'Закрыть обзор':'chat-home','Завершить и вернуться в чат':'chat-home',
    'Настроить сохранение истории чатов':'history-confirm','Сохранять чаты на ПК':'history-confirm',
    'Указать город':'city-ask','Выбрать в настройках':'pref-Weather','Забыть город':'pref-Weather',
    'Вид островка · Часы':'pref-classic','Вид островка · Айлби':'pref-Appearance',
    'Вид островка · Погода':'pref-Weather','Цвет · Сирень':'pref-lilac','Цвет · Бирюза':'pref-Appearance',
    'Масштаб · 115%':'pref-scale','Масштаб · 85%':'pref-lilac',
    'Во время воспроизведения · Круг':'pref-Player','Во время воспроизведения · Строка':'pref-line',
    'Во время воспроизведения · Волна':'pref-wave','Во время воспроизведения · Обычный':'track-regular',
    'Внутри круга · Винил':'vinyl','Внутри круга · Айлби':'planet-player',
    'На паузе · Плеер':'disc-paused','Переименовать':'rename-skill','Показать план':'skill-plan',
    'Учебный пример':'masked','Скрыть кадр':'covered','Возобновить':'masked','Остановить':'pref-Shield',
    'Город для погоды':'pref-Weather','Увеличить текст':'text-large','Уменьшить текст':'pref-Chat',
    'Вернуть размер текста 100%':'pref-Chat','Узкий':'chat-thin','Широкий':'chat-wide',
    'Размер текста':'pref-Chat','Очистить поиск':'pref-Models','Показать все':'pref-Models',
    'Скачать · Qwen 3.5 · 4B':'download','Пауза · Qwen 3.5 · 4B':'qwen',
    'Режим работы':'pref-Performance','Lite':'lite-Performance','Айлби Мини':'chat-home',
    'Открыть историю':'recent','Айлби и погода':'pref-Weather','Только Айлби':'alone',
    'Круг':'track-disc','Волна':'track-wave','Строка':'track-line','Обычный вид':'track-regular',
    'Сирень':'pref-lilac','Часы и плеер':'clock-face','Учусь или работаю':'work-preset',
    'Проверить и показать обновления':'pref-Updates','Перейти к изображению':'pref-Shield',
    'Подготовить задачу':'goal','Проверить задачу':'window-access','Подготовить':'looking',
    'Только обсудить':'chat-home','Остановить задачу':'stopped','Остановить и свернуть':'alone',
    'Вернуться к задаче':'goal','Изменить команду':'chat-home',
}
common.update(hint_links)
home={'Внешний вид':'pref-Appearance','Основные':'pref-General','Музыка':'pref-Player',
      'Режим работы':'pref-Performance','Чат и история':'pref-Chat','Модели':'pref-Models',
      'Навыки':'pref-Skills','Защита эфира':'pref-Shield','Обновления':'pref-Updates','Об Атлейре':'pref-About'}
special={
    'history-confirm':{'Отмена':'pref-Chat'},'rename-skill':{'Отмена':'known-skill'},
    'track-controls':{'Пауза':'track-pause'},'track-pause':{'Продолжить':'track-controls'},
    'track-hold':{'Пауза':'track-pause'},'track-swap':{'Пауза':'track-pause'},
    'player-live':{'Пауза':'player-pause'},'player-pause':{'Воспроизвести':'player-live'},
    'time-dial':{'Запустить':'count-running'},'count-running':{'Пауза':'count-paused'},
    'count-paused':{'Запустить':'count-running'},'pref-Updates':{'Дальше':'update-story'},
    'update-story':{'Назад':'pref-Updates'},'download':{'Пауза':'qwen'},
    'lite-Models':{'Режим работы':'lite-Performance','Команды Windows':'lite-chat'},
    'lite-Performance':{'Полная версия ↗':'pref-Performance'},
    'hint-lag':{'Открыть «Систему»':'system','Как облегчить Atleyra?':'pref-Performance'},
    'hint-weather':{'Внешний вид':'pref-Appearance'},
    'hint-history':{'Показать историю':'recent','Включить сохранение':'history-confirm'},
    'hint-setup':{'Хочу настроить по пунктам':'pref-Home'},
    'hint-scale':{'85%':'pref-Appearance','115%':'pref-scale'},
    'hint-position':{'Остальные позиции':'pref-Appearance'},
    'hint-chatSize':{'Обычный':'chat-home'},
    'hint-voice':{'Начать запись':'dictated'},'skill-plan':{'Вернуться к задаче':'known-skill'},
    'timer-confirm':{'Вернуться к задаче':'chat-home','Выполнить':'count-running'},
    'chat-menu':{'Обзор':'tour-1','Виджеты':'player-live','Настройки':'pref-Home'},
}
prefix={'Ещё ':'chat-menu','Свернуть ':'alone','Выбрать модель.':'pref-Models',
        'Узкий чат':'chat-thin','Широкий чат':'chat-wide','Обычный чат':'chat-home',
        'Размер чата · Узкий':'chat-thin','Размер чата · Широкий':'chat-wide','Размер чата · Обычный':'chat-home',
        'Увеличить текст':'text-large','Сбросить размер текста':'pref-Chat','Все модели':'pref-Models',
        'Задержи курсор':'player-live','Открыть плеер или':'player-live','Город для погоды':'pref-Weather',
        'Остановить задачу':'stopped','Остановить работу':'stopped','Все 128':'pref-Models',
        'Изменить видимость содержимого':'message-open','Черновик · Поставь таймер':'timer-confirm'}

def target(key,text,top):
    title=' '.join(text.split())
    if title.endswith(' · выбрано') or title.endswith(' · выбран'):
        return
    if key in ['pref-Home','lite-Home']:
        topic=title.split(' · ')[0]
        if key=='lite-Home' and topic in ('Режим работы','Модели'):
            return 'lite-Performance' if topic=='Режим работы' else 'lite-Models'
        if topic in home:
            return home[topic]
    if title=='Назад' and top<70:
        if key.startswith('lite-'):
            return 'lite-Home'
        if key in ('pref-Weather','city','city-chosen'):
            return 'pref-Appearance'
        if key=='history-confirm':
            return 'pref-Chat'
        return 'pref-Home'
    if key.startswith('tour-') and title=='Следующая подсказка':
        return 'tour-'+str(int(key[-1])+1)
    if key.startswith('lite-'):
        if title.startswith('Выбрать модель') or title.startswith('Действия.'):
            return 'lite-Models'
        if title.startswith('Показать обзор'):
            return 'lite-tour'
        if title=='Все настройки' or title.startswith('Ещё '):
            return 'lite-Home'
        if title in ('Вернуться в чат','Открыть чат с Айлби','Закрыть обзор','Новый чат','Aylbi Mini'):
            return 'lite-chat'
        if title=='Другие подсказки':
            return 'lite-chat'
    if title in special.get(key,{}):
        return special[key][title]
    if title in common:
        return common[title]
    return next((dest for part,dest in prefix.items() if title.startswith(part)),None)

def hotspots(key,file,w,h):
    links=[]
    def add(x,y,width,height,label,dest):
        repeat=key in ('chat-home','lite-chat') and label in ('Другие подсказки','Новый чат')
        if not dest or (dest==key and not repeat):
            return
        assert dest in scenes, (key, dest)
        left=max(0,x)
        top=max(0,y)
        right=min(x+width,w)
        bottom=min(y+height,h)
        assert left<right and top<bottom, (key,label)
        links.append([dest,' '.join(label.split())]+[round(value*100/extent,3) for value,extent in [
            (left,w),(top,h),(right-left,w),(bottom-top,h)]])
    if file.exists():
        with file.open(encoding='utf-8-sig') as source:
            for a,b,c,d,title in csv.reader(source,delimiter='\t',quoting=csv.QUOTE_NONE):
                add(float(a),float(b),float(c),float(d),title,target(key,title,float(b)))
    if key in ('alone','clock-face','weather-sun','weather-missing','track-regular'):
        add(0,0,w,h,'Открыть чат с Айлби','chat-home')
    if key in ('track-disc','vinyl','planet-player','disc-paused','track-line','track-wave'):
        add(0,0,w if w<100 else w-57,h,'Быстрые кнопки','track-controls')
        if w>=100:
            add(w-57,0,57,h,'Чат с Айлби','chat-home')
    if key in ('track-controls','track-pause','track-hold','track-swap'):
        add(w-57,0,57,h,'Чат с Айлби','chat-home')
    if key=='time-over':
        add(0,0,w,h,'Закрыть сигнал','clock-face')
    if key in ('count-small','watch-small'):
        add(0,0,w,h,'Открыть время','watch-live' if key=='watch-small' else 'count-running')
    if key in ('system','time-dial','player-live','player-pause','count-running','count-paused','watch-live','files','shelf','silent'):
        add(w-66,9,52,40,'Чат с Айлби','chat-home')
        if not file.exists():
            add(13,12,34,34,'Свернуть','alone')
            add(288,12,34,34,'Настройки','pref-Home')
            for i,tab in enumerate(['Плеер','Время','Файлы','Система']):
                add(17+i*90,h-58,89,41,tab,common[tab])
    return links
