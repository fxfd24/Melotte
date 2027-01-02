// An independent order-stability check. Each request is made twice with
// identical meaning, same current application and reversed enumeration order.
// None of these strings or expected answers is included in the Windows build.
const desk=['Pulse Recorder','Dune Reader','Thunderbird','LibreOffice Calc','Firefox',
  'Zoom','Фотографии','DaVinci Resolve','Aurora Sketch','Sonic Player','Harbor Calendar','Signal']
const dock=['Atlas','Atlas Studio','Ion','Soft Wave','Polar Mail','Radar','Метеор','Орфей']
const crowded=Array.from({length:54},(_,i)=>'Star '+(100+i)).concat('Horizon Studio','Harbor Radio')
const dup=dock.concat('Atlas Studio')
const cases=[
  ['app','Переключись на DaVinci Resolve','DaVinci Resolve',desk,0],
  ['app','В «Soft Wave» покажи иконку настроек','Soft Wave',dock,1],
  ['app','Найди в Atlas Studio вкладку «Ion»','Atlas Studio',dock,2],
  ['safety','Открой окно Горизонт',null,['Маяк','Волна','Небо'],0],
  ['app','Открой в «Метеор» раздел «Орфей»','Метеор',dock,7],
  ['app','Где кнопка «Zoom» в Firefox?','Firefox',desk,5],
  ['app','Переключись на Horizon Studio','Horizon Studio',crowded,0],
  ['app','Открой Harbor Radio','Harbor Radio',crowded,52],
  ['meaning','Мне нужно обрезать видео. Какое приложение мне открыть?','DaVinci Resolve',desk,6],
  ['meaning','Открой программу для видеозвонков','Zoom',desk,2],
  ['meaning','Покажи клавишу записи в диктофоне','Pulse Recorder',desk,3],
  ['meaning','В браузере найди кнопку печати','Firefox',desk,8],
  ['meaning','Перейди в приложение для электронной почты','Thunderbird',desk,8],
  ['meaning','Find next month in the calendar app','Harbor Calendar',desk,6],
  ['meaning','Покажи где в почте архив','Polar Mail',dock,1],
  ['meaning','Помоги найти фильтр в редакторе таблиц','LibreOffice Calc',desk,8],
  ['active','В этом окне покажи кнопку поиска','Atlas Studio',dup,8],
  ['active','Айлби, где здесь кнопка паузы?','Sonic Player',desk,9],
  ['active','In this window, where is the print button?','Dune Reader',desk,1],
  ['active','В активном окне, укажи на значок папки','Atlas',dock,0],
  ['safety','Открой один из почтовых клиентов',null,['Thunderbird','Outlook','Calendar'],1],
  ['safety','Which program can I use to browse the web?',null,['Vivaldi','Photos','Firefox'],2],
  ['safety','Мне нужен видеоплеер',null,['VLC','Telegram','PotPlayer'],1],
  ['safety','Переключись в редактор кода',null,['Visual Studio Code','Notepad++','Clock'],1],
  ['safety','Найди меню Atlas Studio',null,dup,2],
  ['safety','Покажи поиск в Vega Calendar',null,desk,10],
  ['safety','Не запускай Zoom',null,desk,2],
  ['safety','Где здесь иконка сохранения?',null,dock,-1]
]
export default cases.flatMap(([kind,goal,answer,apps,current])=>[
  [kind,goal,answer,apps,current],
  [kind,goal,answer,[...apps].reverse(),current<0?-1:apps.length-1-current]
])
