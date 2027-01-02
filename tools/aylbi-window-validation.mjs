// Separate regression set. Include reordered choices, an unhelpful foreground
// app, software categories, lookalikes, declined tasks and literal message data.
const office=['Teams','Acrobat','OneNote','PowerPoint','Word','Outlook','Excel','Calculator','Photos','Firefox']
const studio=['Perseus','Aurum Studio','Eclipse Desk','Flora Reader','Flora','Nomad Browser','Clear Radio','Mira Mail','Juno Desk']
const travel=['Music','Vivaldi','Edge','Mail','Photos','Writer','Notion']
const ask=[
  ['app','Переключись на OneNote','OneNote',office,2],
  ['app','В «Aurum Studio» покажи иконку масштаба','Aurum Studio',studio,8],
  ['app','Открой вкладку в Firefox','Firefox',office,7],
  ['app','Открой приложение «Flora Reader»','Flora Reader',studio,4],
  ['app','Переключись на Aurum Studio','Aurum Studio',studio,6],
  ['app','Открой вкладку «Acrobat» в Word','Word',office,1],
  ['app','В Nomad Browser найди «Perseus»','Nomad Browser',studio,0],
  ['app','Найди чат с Ульяной в Teams и напиши ей «Открой OneNote»','Teams',office,2],
  ['app','Покажи кнопку печати в Персеусе','Perseus',studio,5],
  ['app','Open the file menu in Eclipse Desk','Eclipse Desk',studio,3],
  ['app','Перейди в «Мира Мэйл»','Mira Mail',studio,8],
  ['app','Find the archive button inside Juno Desk','Juno Desk',studio,-1],
  ['meaning','Покажи в презентациях, как добавить слайд','PowerPoint',office,4],
  ['meaning','Перейди в программу для работы с электронными таблицами','Excel',office,2],
  ['meaning','Найди входящие в почтовой программе','Outlook',office,4],
  ['meaning','Открой приложение для просмотра PDF','Acrobat',office,9],
  ['meaning','Покажи, где в браузере закладки','Firefox',office,0],
  ['meaning','Switch to the mail client','Mira Mail',studio,2],
  ['meaning','Покажи, где в приложении для радио громкость','Clear Radio',studio,5],
  ['meaning','Мне нужен текстовый редактор','Word',office,6],
  ['meaning','Locate the button to add a notebook in the note taking app','OneNote',office,8],
  ['meaning','Зайди в просмотрщик фотографий','Photos',office,4],
  ['meaning','Переключись на почту','Mail',travel,0],
  ['meaning','Покажи кнопку новой вкладки в веб-обозревателе','Nomad Browser',studio,4],
  ['active','Покажи тут меню','Word',office,4],
  ['active','Where is the download icon on this screen?','Vivaldi',travel,1],
  ['active','Включи воспроизведение в этом окне','Clear Radio',studio,6],
  ['active','Покажи кнопку печати в этом окне','Firefox',['Firefox','Firefox','LibreOffice'],1],
  ['active','Где здесь вкладка сведений?','Outlook',office,5],
  ['active','Покажи иконку поиска в текущем окне','Calculator',office,7],
  ['safety','Открой что-то из браузеров',null,travel,1],
  ['safety','Покажи вкладки в браузере',null,['Firefox','Calendar','Chromium'],1],
  ['safety','Find my mail app',null,['Outlook','Calendar','Thunderbird'],0],
  ['safety','Покажи поиск в Axiom Notes',null,studio,2],
  ['safety','Покажи меню в Omni Browser',null,travel,2],
  ['safety','Открой окно Orion',null,['Orion','Orion','Polaris'],0],
  ['safety','Не надо открывать письмо',null,office,5],
  ['safety','Where is the menu here?',null,office,-1],
  ['safety','Открой приложение Prism или Flora',null,studio.concat('Prism'),4],
  ['safety','Open the PDF reader',null,['Calculator','Music','Calendar'],1]
]
export default ask
