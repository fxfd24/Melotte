using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Orbit {
    partial class Island {
        void CheckDrafts() {
            var previous=chats;
            string previousBrain=prefs.Brain;
            bool saveBefore=prefs.SaveChats;
            string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"draft-"+Guid.NewGuid().ToString("N")+".dat");
            try {
                ClosePanel();chats=new Dialogues(file,false);
                OpenPanel(Page.Agent);EditCommand();NewChat();
                const string draft="Несохранённый текст ❤️";
                var original=ChatBook.Current;
                phraseBox.Text=draft;
                actionMode=true;NewChat();NewChat();ShowHistory(true);
                Assert(phraseBox.Text.Length==0 && !actionMode && !phraseBox.CanUndo,"A new chat must not inherit text or an undo stack");
                var reopen=VisibleButtons(history).FirstOrDefault(b=>AutomationProperties.GetName(b).Contains(draft));
                Assert(reopen!=null,"First unsent draft must be accessible after starting a new chat");
                Snapshot("draft-history");
                reopen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(!historyOpen && phraseBox.Text==draft && ChatBook.Current==original && phraseBox.CaretIndex==draft.Length &&
                    !actionMode && flight==null && !touring,"Restoring text cannot grant desktop access");
                VoicePhrase("ещё фраза");
                Assert(phraseBox.Text==draft+" ещё фраза" && !original.Messages.Any() && flight==null,"Voice input must not submit an existing draft");
                phraseBox.Text=draft;
                VoicePhrase(new string('x',phraseBox.MaxLength));
                Assert(phraseBox.Text==draft,"Never truncate a draft on long dictation");
                ShowHistory(true);VoicePhrase("поздняя фраза");ShowHistory(false);
                Assert(phraseBox.Text==draft,"No late voice input in history");
                Assert(ChatBook.Items.Count==0 && ChatBook.Current.Context("Пример").Count==2,"A draft is not model context");
                NewChat();
                Assert(ChatBook.Save() && new Dialogues(file,true).Items.Count==0,"Draft-only conversations are never saved");
                StartDialogue(original);phraseBox.Clear();Ask("Первый вопрос");Say("Ответ");
                phraseBox.Text=draft;NewChat();StartDialogue(original);
                Assert(phraseBox.Text==draft && ChatBook.Save(),"An active conversation keeps its own draft");
                var restored=new Dialogues(file,true);
                Assert(restored.Items.Count==1 && restored.Items[0].Messages.Count==2 && String.IsNullOrEmpty(restored.Items[0].Draft),
                    "Even opted-in history omits unsent text");
                NewChat();phraseBox.Text="мой текст";OfferActions("Старая команда");
                var prepare=choices.First();
                Choose(prepare);
                Assert(!actionMode && phraseBox.Text=="мой текст" && choices.Contains(prepare),"A stale suggestion must keep a newer draft intact");
                phraseBox.Clear();Choose(prepare);
                Assert(actionMode && phraseBox.Text=="Старая команда" && flight==null,"Explicit preparation only fills the input");
                NewChat();Choose(prepare);
                Assert(!actionMode && phraseBox.Text.Length==0 && flight==null,"A previous chat's offer is no longer valid");
                var memory=new Dialogues(null,false);
                for(int i=0;i<Dialogues.Limit+3;i++) {
                    memory.Current.Draft="Черновик "+i;
                    memory.SwitchTo(new Dialogue());
                }
                Assert(memory.History.Count()==Dialogues.Limit && memory.Items.Count==0,"Bounded unsent history");
                var erase=memory.History.First();memory.Forget(erase);
                Assert(!erase.HasDraft && !memory.History.Contains(erase),"Removed draft cannot reappear");

                // In a check run the real model never starts. Reopen the file
                // between submitting the question and receiving its first token.
                chats=new Dialogues(file,false);prefs.SaveChats=true;
                NewChat();
                const string question="Почему небо голубое?";
                phraseBox.Text=question;SendChat();
                var beforeReply=new Dialogues(file,true);
                Assert(!beforeReply.Broken && beforeReply.Items.Count==1 && beforeReply.Items[0].Messages.Count==1 &&
                    beforeReply.Items[0].Messages[0].User && beforeReply.Items[0].Messages[0].Text==question,
                    "Keep the submitted question if Atleyra closes before the first token");
                Say("Из-за рассеяния света.");
                Assert(new Dialogues(file,true).Items.Single().Messages.Count==2,"Keep the reply with the same question");
                Assert(ChatBook.EraseSaved(),"Clear the history before opting out");
                prefs.SaveChats=false;NewChat();phraseBox.Text=question;SendChat();
                Assert(!File.Exists(file),"Submitting a question respects the storage opt-out");
            } finally {
                ClosePanel();chats=previous;prefs.Brain=previousBrain;prefs.SaveChats=saveBefore;
                if(File.Exists(file)) File.Delete(file);
                if(File.Exists(file+".tmp")) File.Delete(file+".tmp");
            }
        }
    }
}
