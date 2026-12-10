using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Colossal;
using Game.UI.Localization;
using Game.UI.Widgets;
using Newtonsoft.Json;

namespace RoadStyleIntoKorea {
    internal sealed class BundledLocale : IDictionarySource {
        static readonly Dictionary<string,string> names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
   {"en-US","English"},{"ko-KR","한국어"},{"zh-HANS","简体中文"},{"zh-HANT","繁體中文"},
   {"ja-JP","日本語"},{"pt-BR","Português (Brasil)"},{"es-ES","Español"},{"fr-FR","Français"},
   {"de-DE","Deutsch"},{"ru-RU","Русский"},{"ar-SA","العربية الفصحى"},{"arz-EG","العربية المصرية"},
   {"bn-BD","বাংলা"},{"ha-NG","Hausa"},{"hi-IN","हिन्दी"},{"id-ID","Bahasa Indonesia"},
   {"mr-IN","मराठी"},{"pcm-NG","Naijá (Nigerian Pidgin)"},{"sw-KE","Kiswahili"},
   {"te-IN","తెలుగు"},{"ur-PK","اردو"},{"vi-VN","Tiếng Việt"},{"it-IT","Italiano"},{"pl-PL","Polski"}
  };
        internal static readonly string[] Languages = names.Keys.ToArray();
        readonly Settings settings;
        readonly string gameLocale;
        string cachedLocale;
        Dictionary<string,string> entries;

        internal BundledLocale(Settings settings, string gameLocale) {
            this.settings = settings;
            this.gameLocale = gameLocale;
        }

        internal static string Resolve(string choice, string gameLocale) {
            var requested = (string.IsNullOrEmpty(choice) || choice == "auto" ? gameLocale : choice) ?? "";
            var id = requested.Replace('_', '-');
            var exact = Languages.FirstOrDefault(key => string.Equals(id, key, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;
            if (id.Equals("ar-EG", StringComparison.OrdinalIgnoreCase)) return "arz-EG";
            var language = id.Split(new[] {'-'})[0];
            if (language.Equals("zh", StringComparison.OrdinalIgnoreCase)) {
                var traditional = id.Split(new[] {'-'}).Any(part => new[]{"Hant","TW","HK","MO"}.Contains(part, StringComparer.OrdinalIgnoreCase));
                return traditional ? "zh-HANT" : "zh-HANS";
            }
            return Languages.FirstOrDefault(key => key.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase)) ?? "en-US";
        }

        internal static DropdownItem<string>[] Choices() {
            var choices = new List<DropdownItem<string>> {
                new DropdownItem<string> {value = "auto", displayName = LocalizedString.Id("RSIK.GameLanguage")}
            };
            foreach (var entry in names)
                choices.Add(new DropdownItem<string> {value = entry.Key, displayName = LocalizedString.Value(entry.Value)});
            return choices.ToArray();
        }

        public IEnumerable<KeyValuePair<string,string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string,int> indexCounts) {
            var id = Resolve(settings.Language, gameLocale);
            if (cachedLocale != id) {
                var native = new Locale(settings, id == "ko-KR").ReadEntries(errors, indexCounts);
                var result = native.ToDictionary(pair => pair.Key, pair => pair.Value);
                if (id != "en-US" && id != "ko-KR") {
                    using (var stream = typeof(BundledLocale).Assembly.GetManifestResourceStream("RoadStyleIntoKorea.Languages." + id + ".json"))
                    using (var reader = new StreamReader(stream)) {
                        var translations = JsonConvert.DeserializeObject<Dictionary<string,string>>(reader.ReadToEnd());
                        foreach (var pair in translations)
                            if (result.ContainsKey(pair.Key) && !string.IsNullOrWhiteSpace(pair.Value)) result[pair.Key] = pair.Value;
                    }
                }
                CityRestoreHints.AddTranslations(result,id);
                entries = result;
                cachedLocale = id;
            }
            return entries;
        }

        public void Unload() { }
    }
}
