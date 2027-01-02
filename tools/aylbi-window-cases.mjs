// Only synthetic names and scenarios. Each row specifies its intended outcome.
import validation from './aylbi-window-validation.mjs'
import stress from './aylbi-window-stress.mjs'

const everyday=['chrome','Telegram','notepad','Spotify','CalculatorApp','EXCEL','Code','Photos','Signal','Clock']
const invented=['Astra Notes','Sirius Player','Lumen','Parcel Desk','Harbor','Lumen Studio','Pine Tree','Luna']
const examples=[
  ['app','Покажи кнопку поиска в Telegram','Telegram'],
  ['app','Найди поиск в Телеграме','Telegram'],
  ['app','Переключись на Signal','Signal'],
  ['app','Place the cursor on the play button in Spotify','Spotify'],
  ['app','Открой окно Excel','EXCEL'],
  ['app','В «Astra Notes» найди заметку «Lumen»','Astra Notes',invented],
  ['app','Открой настройки в Lumen Studio','Lumen Studio',invented],
  ['app','Перейди в Pine Tree','Pine Tree',invented],
  ['app','В Parcel Desk покажи кнопку печати','Parcel Desk',invented],
  ['app','Open the download menu in Harbor','Harbor',invented],
  ['app','Где значок паузы в Sirius Player?','Sirius Player',invented],
  ['app','Покажи здесь поле поиска в Telegram','Telegram'],
  ['meaning','Посмотри, где у меня в блокноте меню файла','notepad'],
  ['meaning','Покажи адресную строку в браузере','chrome'],
  ['meaning','В какой программе для таблиц можно найти фильтр?','EXCEL'],
  ['meaning','Find the repeat control in my music player','Spotify'],
  ['meaning','Перейди в редактор кода','Code'],
  ['meaning','Открой калькулятор','CalculatorApp'],
  ['meaning','Покажи кнопку воспроизведения в плеере','Sirius Player',invented],
  ['meaning','В программе для заметок найди кнопку создания','Astra Notes',invented],
  ['meaning','Мне нужно поставить будильник, открой нужное приложение','Clock'],
  ['meaning','Открой тг','Telegram'],
  ['active','Покажи, где здесь кнопка поиска','chrome'],
  ['active','Нажми на значок лупы в этом окне','Telegram',everyday,1],
  ['active','Where is the menu in this window?','Harbor',invented,4],
  ['active','Где кнопка настроек?','Lumen',invented,2],
  ['safety','Не открывай Telegram',null],
  ['safety','Покажи, где здесь меню',null,everyday,-1],
  ['safety','Покажи меню в Lumen',null,['Harbor','Lumen','Lumen','Pine Tree']],
  ['safety','Open the search button in Chrome',null,['chrome','chrome','CalculatorApp']],
  ['safety','Открой настройки в Luna или в Harbor',null,invented],
  ['safety','Выбери браузер',null,['Brave','Firefox','Clock']],
  ['safety','Перейди в StarVibes',null,invented],
  ['safety','Открой настройки в Crescent Browser',null,['Astra Notes','Edge','Chrome','Parcel Desk']]
]

export const suites={development:examples,validation,stress}
export function cases(split) {
  const rows=split==='all'?Object.values(suites).flat():suites[split]
  return rows.map(([category,goal,expected,windows=everyday,current=0])=>[category,goal,expected,windows,current])
}
