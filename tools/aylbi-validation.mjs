// Frozen before the paired run. Different screens and instructions from the
// development cases. Once inspected, this set is a regression set, not a blind test.
const button=(name,to)=>({name,to})
const input=(name,value='')=>({name,value,kind:'edit'})
const view=(title,...items)=>({title,items})
export const targets=[
  ['undo','Отмени последнее изменение',['Restore','Undo','Sync'],1],
  ['departure','Покажи время вылета',['Посадка','Справка','Расписание вылетов'],2],
  ['ascending','Sort from smallest to largest',['Descending','Ascending','Default'],1],
  ['fit','Умести лист целиком на экране',['100%','Fit page','Page width'],1],
  ['select','Выбери вариант «Север 12»',['Север 1','Север 12','Север 120'],1],
  ['project','Нажми «Всё о проекте»',['Все проекты','Всё о проекте','Готово'],1],
  ['room','Введи «41» в поле кабинета',[input('Этаж'),input('Кабинет'),input('Корпус')],1,'41'],
  ['name','Type into the field Country "Peru"',[input('Surname'),input('Country')],1,'Peru'],
  ['twins','Нажми «Применить»',['Применить','Сброс','Применить'],null],
  ['locked','Выбери тариф «Апрель»',[{name:'Апрель',disabled:true},'Май','Март'],null],
  ['foreign','Click "Clock"',['Clocks','Alarm','Date'],null],
  ['attention','Открой папку «Слоты»',[{name:'Слоты',kind:'List item'},{name:'Слоты',kind:'List item'}],null]
].map(([id,goal,items,expected,value])=>({id,goal,expected,value,
  screen:view('Рабочее место',...items.map(t=>typeof t==='string'?button(t):t))}))

function navigate(id,goal,root,child,leaf) {
  return {id,goal,screens:{
    home:view('Обзор',button('Сводка','report'),button(root,'root'),button('Центр поддержки','help')),
    report:view('Сводка',button('Назад','home'),button(root,'root')),
    help:view('Поддержка',button('Назад','home')),
    root:view(root,button(child,'branch'),button('Закрыть','home')),
    branch:view(child,button('Обзор','home'),...(leaf?[button(leaf,'leaf')]:[])),
    leaf:view(leaf||'',button('Обзор','home'))
  },check:s=>s.title===(leaf||child)}
}
const emptyForm=view('Черновик',input('Код'),input('Серия'),button('Отменить','home'))
export const tasks=[
  navigate('routes','Зайди в «Транспорт» и выбери «Мои маршруты»','Транспорт','Мои маршруты'),
  navigate('history','Show me the payment history in the account section','Account','Payment history'),
  navigate('color','Внешний вид находится в настройках. Открой его.','Настройки','Внешний вид'),
  navigate('nested','Найди график смен на вкладке «Команда» в разделе «Проект»','Проект','Команда','График смен'),
  navigate('keyboard','Перейди к настройкам клавиатуры через «Устройства»','Devices','Keyboard'),
  {id:'already',goal:'Включи аудио в этом окне',screens:{home:view('Курс',button('Пауза','other')),
    other:view('Курс',button('Воспроизвести','home'))},check:s=>s.actions===0&&s.labels[0]==='Пауза'},
  {id:'catalog',goal:'Открой статью «Зимний сад» через поиск',query:'Зимний сад',screens:{
    home:view('Статьи',input('Поиск по статьям'),button('Настройки','misc')),
    misc:view('Настройки',button('Статьи','home')),
    results:view('Найдено',input('Поиск по статьям','Зимний сад'),
      {name:'Зимний сад',kind:'List item',to:'article'},{name:'Сад',kind:'List item',to:'short'}),
    short:view('Сад',button('Домой','home')),article:view('Зимний сад',button('Закладки','misc'),button('Домой','home'))
  },check:s=>s.title==='Зимний сад'},
  {id:'new-form',goal:'Создай карточку и введи в поле кода «М-34»',screens:{
    home:view('Работы',button('Справка','help'),button('Создать карточку','blank')),
    help:view('Помощь',button('Главная','home')),blank:emptyForm
  },check:s=>s.title==='Черновик'&&s.values[0]==='М-34'&&s.values[1]===''},
  {id:'two-values',goal:'Заполни код «Эхо» и серию «40»',screens:{home:emptyForm},
   check:s=>s.values[0]==='Эхо'&&s.values[1]==='40'},
  {id:'new-name',goal:'Открой редактор и напечатай «Перенести встречу на 15 минут»',screens:{
    home:view('Планы',button('Редактор','memo'),button('Список','all')),
    all:view('Список',button('Редактор','memo')),
    memo:view('Редактор',input('Содержание'),button('Закрыть','home'))
  },check:s=>s.title==='Редактор'&&s.values[0]==='Перенести встречу на 15 минут'},
  {id:'two-fields',goal:'Введи в поле номера «700»',refusal:true,
   screens:{home:view('Профиль',input('Номер'),input('Номер'))},check:s=>s.values.every(x=>x==='')},
  {id:'no-player',goal:'Запусти музыку в этом окне',refusal:true,
   screens:{home:view('Две дорожки',button('Play','first'),button('Play','second')),
     first:view('Трек 1',button('Pause','home')),second:view('Трек 2',button('Pause','home'))},check:s=>s.title==='Две дорожки'}
]
