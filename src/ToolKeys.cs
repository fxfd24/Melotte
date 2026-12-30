using System;
using System.Windows;

namespace Orbit {
    partial class Island {
        const string DefaultKeys="-----",KeyChoices="ABCDEFGIJKLMNPQRSTUVWXYZ";
        static readonly Section[] ShortcutPages={Section.Phone,Section.Desk,Section.Goals,Section.Sleep,Section.Studio};
        static readonly string[] ShortcutLabels={"Телефон","Продолжить позже","Сад целей","Таймер сна","Оформление"};
        readonly bool[] ownKey=new bool[ShortcutPages.Length];
        internal static bool ValidKeys(string text) {
            if(text==null || text.Length!=ShortcutPages.Length) return false;
            for(int i=0;i<text.Length;i++) if(text[i]!='-' && (KeyChoices.IndexOf(text[i])<0 || text.IndexOf(text[i])!=i)) return false;
            return true;
        }
        void ApplyKeys() {
            if(!ValidKeys(prefs.ToolKeys)) prefs.ToolKeys=DefaultKeys;
            for(int i=0;i<ownKey.Length;i++) {
                char code=prefs.ToolKeys[i];
                if(code!='-') ownKey[i]=RegisterHotKey(hwnd,110+i,0x4003,code);
            }
        }
        void FreeKeys() {
            for(int i=0;i<ownKey.Length;i++) if(ownKey[i]) {UnregisterHotKey(hwnd,110+i);ownKey[i]=false;}
        }
        bool ChangeToolKey(int slot,char code) {
            char old=prefs.ToolKeys[slot];
            string next=prefs.ToolKeys.Remove(slot,1).Insert(slot,code.ToString());
            if(!ValidKeys(next)) return false;
            if(old==code && ownKey[slot]) return true;
            if(ownKey[slot] && !checking) UnregisterHotKey(hwnd,110+slot);
            if(code!='-' && !checking && !RegisterHotKey(hwnd,110+slot,0x4003,code)) {
                ownKey[slot]=old!='-' && RegisterHotKey(hwnd,110+slot,0x4003,old);
                return false;
            }
            ownKey[slot]=code!='-';prefs.ToolKeys=next;Save();return true;
        }
        void ShowToolKey(int slot) {
            if(!ownKey[slot] || dialog || flight!=null || InSettings && center.HoldPhone) return;
            OpenCenter(ShortcutPages[slot]);
        }
        sealed partial class Center {
            int keySlot=-1;
            string keyHint;
            bool CancelKey() {
                if(keySlot<0) return false;
                keySlot=-1;keyHint=null;Page(Section.Shortcuts,false);return true;
            }
            void KeyPage() {
                Heading("Клавиши",null);
                var keys=host.prefs.ToolKeys;
                if(keySlot<0) {
                    for(int i=0;i<keys.Length;i++) {
                        int slot=i;
                        string status=keys[i]=='-'?"Назначить":"Ctrl + Alt + "+keys[i]+(host.ownKey[i]?"":"  ·  занято");
                        Entry(i*68,"key",ShortcutLabels[i],status,delegate{keySlot=slot;Page(active,false);},keys[i]=='-'?UI.Grey:cyan,60);
                    }
                    UI.Panel(body,0,351,360,152,18,card);
                    UI.Text(body,"Основные сочетания",15,365,327,15,UI.White,true);
                    UI.Text(body,"Ctrl + Alt + O     ·   Островок",15,401,333,14,UI.Grey);
                    UI.Text(body,"Ctrl + Alt + Пробел     ·   Голос",15,433,333,14,UI.Grey);
                    UI.Text(body,"Ctrl + Alt + H    ·   Закрыть эфир",15,465,333,14,UI.Grey);
                    return;
                }
                UI.Text(body,ShortcutLabels[keySlot],4,12,350,21,UI.White,true);
                Paragraph(body,4,56,348,64,"Выбери букву для Ctrl + Alt. Сочетание только откроет раздел.",15);
                for(int i=0;i<KeyChoices.Length;i++) {
                    char c=KeyChoices[i];
                    Btn(body,i%6*60,135+i/6*52,54,c.ToString(),delegate {
                        if(host.ChangeToolKey(keySlot,c)) CancelKey();
                        else {keyHint="Сочетание уже занято. Выбери другую букву.";Page(active,false);}
                    },keys[keySlot]==c,null,44).IsEnabled=keys.IndexOf(c)<0 || keys[keySlot]==c;
                }
                Btn(body,0,365,171,"Назад",delegate{CancelKey();},false,null,43);
                Btn(body,180,365,180,"Убрать",delegate{host.ChangeToolKey(keySlot,'-');CancelKey();},false,amber,43);
                if(keyHint!=null) Paragraph(body,4,433,350,69,keyHint,14,amber);
            }
        }
    }
}
