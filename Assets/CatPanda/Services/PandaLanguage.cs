using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    public sealed partial class PandaServices
    {
        const string LanguageKey="CatPanda.Language.v1";
        static readonly string[] Codes={"en","fr","tr","pt","es","ar","de","id","nl","it","pl","ru","ja","ko","uk"};
        static readonly string[] Native={"English","Français","Türkçe","Português","Español","العربية","Deutsch","Bahasa Indonesia","Nederlands","Italiano","Polski","Русский","日本語","한국어","Українська"};
        static readonly SystemLanguage[] Systems={SystemLanguage.English,SystemLanguage.French,SystemLanguage.Turkish,SystemLanguage.Portuguese,SystemLanguage.Spanish,SystemLanguage.Arabic,SystemLanguage.German,SystemLanguage.Indonesian,SystemLanguage.Dutch,SystemLanguage.Italian,SystemLanguage.Polish,SystemLanguage.Russian,SystemLanguage.Japanese,SystemLanguage.Korean,SystemLanguage.Ukrainian};
        static readonly Dictionary<string,string> Words=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string,string> Aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
            {"Quality","Graphics quality"},{"Inventory full","Hands full! Place or drop an item."},{"Choose a matching rack","Wrong rack"},
            {"Pick a toy first","Pick up an item first."},{"Rack complete","Rack complete!"},{"Search already active","Search already active — no charge"},
            {"Haptics","Vibration"},{"Close","Back"}
        };
        public static string Language { get; private set; }="en";
        public static Font CurrentFont { get; private set; }
        public static event Action LanguageChanged;
        static string DeviceCode(SystemLanguage lang){int i=Array.IndexOf(Systems,lang);return i<0?"en":Codes[i];}
        static string FontName(string code) => code switch
        {
            "ar" => "Arabic",
            "ja" => "Japanese",
            "ko" => "Korean",
            // This Lilita One file lacks Cyrillic and some Polish and Turkish letters.
            "ru" or "uk" or "pl" or "tr" => "Latin",
            _ => "LilitaOne/LilitaOne-Regular"
        };
        static void LoadLanguage(string code)
        {
            Language=Array.IndexOf(Codes,code)<0?"en":code;
            Words.Clear();
            var asset=Resources.Load<TextAsset>("CatPanda/Locale/"+Language);
            if(asset){
                foreach(var line in asset.text.Split('\n')){
                    int tab=line.IndexOf('\t');
                    if(tab<=0)continue;
                    Words[line.Substring(0,tab)]=line.Substring(tab+1).TrimEnd('\r').Replace("\\_"," ");
                }
            }
            CurrentFont=Resources.Load<Font>("CatPanda/Locale/Fonts/"+FontName(Language));
        }
        static string TranslateText(string key,string amount=null)
        {
            if(string.IsNullOrEmpty(key))return key;
            string result=key;
            if(Language!="en"){
                if(Words.TryGetValue(key,out var match))result=match;
                else if(Aliases.TryGetValue(key,out var alias)&&Words.TryGetValue(alias,out match))result=match;
            }
            // Insert numbers before Arabic shaping can reorder placeholder braces.
            if(amount!=null)result=result.Replace("{0}",amount);
            return Language=="ar"?LabArabic.Shape(result):result;
        }
        void SelectLanguage(string code)
        {
            LoadLanguage(code);PlayerPrefs.SetString(LanguageKey,Language);PlayerPrefs.Save();
            bool firstRun=choosingLanguage;
            choosingLanguage=false;ApplyFonts();LanguageChanged?.Invoke();
            if(Player)Player.RefreshPreferences();
            if(firstRun)ShowPage(Page.Welcome);
            else ClosePanel();
        }
        void ApplyFonts()
        {
            if(!CurrentFont||!Player)return;
            foreach(var text in Player.GetComponentsInChildren<Text>(true))text.font=CurrentFont;
        }
    }
}
