using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace Orbit {
    partial class Island {
        Canvas modelEntry;
        Button chooseLocal,continueIsland;
        TextBlock modelPrivacy;
        int modelSelection;
        bool HasLocalModel(Model model) {
            return model!=null && (checking && testModelFiles!=null?testModelFiles(model):Models.Ready(model));
        }
        string checkedBrain;
        bool hasFiles,ollamaAvailable,probingLocal;
        // Only the isolated UI harness supplies synthetic installed files.
        Func<Model,bool> testModelFiles;
        string BrainKey {
            get {
                string key=prefs.Brain;
                if(String.IsNullOrEmpty(key)) return "";
                if(Model.Ollama(key)) return ollamaAvailable?key:"";
                if(checkedBrain!=key) {
                    var model=Model.Find(key);
                    hasFiles=HasLocalModel(model);
                    checkedBrain=key;
                }
                return hasFiles?key:"";
            }
        }
        bool AgentReady {get{return BrainKey.Length!=0;}}
        // Revalidate on entry and on a new request, never on every animation
        // frame or token. Losing files does not run a different model.
        bool RequireModel() {
            checkedBrain=null;
            if(AgentReady) return true;
            actionMode=false;
            ClearChoices();
            if(touring) EndTour();
            if(chatArea!=null) ChatPaint(false);
            return false;
        }
        async void CheckSavedOllama() {
            if(checking || !Model.Ollama(prefs.Brain) || probingLocal || ollamaAvailable) return;
            int selection=modelSelection;
            probingLocal=true;
            bool available=false;
            try {available=await LocalBrain.OllamaReady(CancellationToken.None);}
            catch(Exception) { /* The local runtime may not be running yet. */ }
            finally {probingLocal=false;}
            if(!available || selection!=modelSelection || !Model.Ollama(prefs.Brain) || Dispatcher.HasShutdownStarted) return;
            ollamaAvailable=true;
            ChatPaint(false);
            if(IsChat && !menuShown && !historyOpen && IsActive) FocusChatEntry();
        }
        void FocusChatEntry() {
            if(historyOpen) {historyButton.Focus();return;}
            if(AgentReady) phraseBox.Focus();
            else chooseLocal.Focus();
        }
        void BuildModelEntry() {
            modelEntry=UI.Box(commandPage,0,0,360,123);
            chooseLocal=UI.Button(modelEntry,0,0,360,50,"Выбрать модель","Выбрать модель для Айлби",
                delegate {OpenCenter(Section.Models);},Finish,19);
            chooseLocal.Foreground=UI.Dark;chooseLocal.FontSize=16;
            continueIsland=UI.Button(modelEntry,0,56,360,40,"К виджетам","Открыть виджеты без модели",
                delegate {Switch(lastPage);},UI.Clear,16);
            continueIsland.Foreground=UI.White;continueIsland.FontSize=14.5;
            modelPrivacy=UI.Text(modelEntry,"",0,101,360,12.8,sideInk,false,TextAlignment.Center);
        }
        void LayoutModelEntry(double w,double h) {
            modelEntry.Width=chooseLocal.Width=continueIsland.Width=modelPrivacy.Width=Math.Min(396,w);
            Canvas.SetLeft(modelEntry,(w-modelEntry.Width)*.5);
            Canvas.SetTop(modelEntry,h-144);
        }
        void ModelWelcome(double w,double h) {
            double block=Math.Min(w,420);
            bool small=h<288;
            double art=Math.Min(small?.66:1,Math.Min(w/360,Math.Max(0,(h-146)/112)));
            double skyHeight=112*art;
            welcome.Width=block;welcome.Height=skyHeight+142;
            Canvas.SetLeft(welcome,(w-block)*.5);Canvas.SetTop(welcome,Math.Max(0,(h-welcome.Height)*.45));
            UI.Show(welcomeSky,art>0);UI.Show(heroButton,false);
            welcomeSky.Width=360*art;welcomeSky.Height=skyHeight;
            Canvas.SetLeft(welcomeSky,(block-welcomeSky.Width)*.5);
            UI.Show(welcomeTitle,true);UI.Show(heroNote,true);
            welcomeTitle.Width=block;welcomeTitle.FontSize=small?22:26;
            Canvas.SetTop(welcomeTitle,skyHeight+3);
            heroNote.TextWrapping=TextWrapping.Wrap;heroNote.Width=Math.Min(block-10,349);
            heroNote.FontSize=small?14.2:15.5;
            Canvas.SetLeft(heroNote,(block-heroNote.Width)*.5);
            Canvas.SetTop(heroNote,skyHeight+(small?42:48));
            ShowHints();
        }
        void ModelEntryText(bool ready) {
            if(ready) {
                welcomeTitle.Text="Чем помочь?";
                heroNote.Text=actionMode?"Открывай программы и управляй окнами":"Общаемся на твоём компьютере";
                return;
            }
            bool loading=loadingModel!=null;
            bool missing=Model.Neural(prefs.Brain);
            welcomeTitle.Text=loading?"Загружаю модель":missing?"Модель недоступна":"Привет! Я Айлби";
            heroNote.Text=loading?"После загрузки проверю файлы на этом ПК. В каталоге можно поставить загрузку на паузу.":
                missing?"Проверь установленную модель или выбери другую. Чаты и виджеты останутся на месте.":
                "Я твой ИИ-агент. Чтобы отвечать на вопросы и выполнять задачи на компьютере, мне нужна локальная модель.";
            chooseLocal.Content=loading?"Посмотреть загрузку":"Выбрать модель";
            UI.Name(chooseLocal,loading?"Посмотреть загрузку модели":"Выбрать модель для Айлби");
            modelPrivacy.Text=prefs.SaveChats?"История чатов хранится на этом ПК":"История чатов доступна до выхода";
        }
    }
}
