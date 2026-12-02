using System;using System.IO;using System.Reflection;using System.Runtime.Serialization;using System.Collections.Generic;using System.Text;using System.Web.Script.Serialization;
class Program {
 static int Main(string[] args){
  try { Export(args); return 0; }
  catch(Exception ex) {
   for(var error=ex;error!=null;error=error.InnerException)
    Console.Error.WriteLine(error.GetType().FullName+" "+error.Message);
   return 1;
  }
 }
 static void Export(string[] args){
  AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{var name=new AssemblyName(e.Name).Name+".dll";foreach(var dir in new[]{args[0],args[1]}){var p=Path.Combine(dir,name);if(File.Exists(p))return Assembly.LoadFrom(p);}return null;};
  var a=Assembly.LoadFrom(Path.Combine(args[0],"RoadStyleIntoKorea.dll"));
  var mod=FormatterServices.GetUninitializedObject(a.GetType("RoadStyleIntoKorea.Mod"));
  // Match the game's constructor-bypassing factory, not Activator.CreateInstance.
  var sourcesProperty=mod.GetType().GetProperty("BundledLocales",BindingFlags.Instance|BindingFlags.NonPublic);
  if(sourcesProperty==null)throw new Exception("Missing constructor-independent locale registry; field initializers do not run in ModManager");
  if(sourcesProperty!=null){
   var first=sourcesProperty.GetValue(mod,null);
   if(first==null||!Object.ReferenceEquals(first,sourcesProperty.GetValue(mod,null)))throw new Exception("Zero-initialized mod locale registry failed");
   var sources=(System.Collections.IDictionary)first;sources.Add("test",null);sources.Clear();
   Console.WriteLine("PASS: constructor-bypassed mod initializes and reuses locale registry");
  }
  var settings=Activator.CreateInstance(a.GetType("RoadStyleIntoKorea.Settings"),new[]{mod});
  Directory.CreateDirectory(args[2]);
  foreach(var ko in new[]{false,true}){
   var type=a.GetType("RoadStyleIntoKorea.Locale");var locale=Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{settings,ko},null);
   var entries=(IEnumerable<KeyValuePair<string,string>>)type.GetMethod("ReadEntries").Invoke(locale,new object[]{null,null});
   var d=new SortedDictionary<string,string>();foreach(var kv in entries)d.Add(kv.Key,kv.Value);
   File.WriteAllText(Path.Combine(args[2],ko?"ko-KR.json":"en-US.json"),new JavaScriptSerializer().Serialize(d),new UTF8Encoding(false));Console.WriteLine((ko?"ko-KR":"en-US")+": "+d.Count+" keys; "+settings.GetType().GetMethod("GetSettingsLocaleID").Invoke(settings,null));
  }
  var bundled=a.GetType("RoadStyleIntoKorea.BundledLocale");
  var localeIds=(string[])bundled.GetField("Languages",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
  var languageOption=settings.GetType().GetProperty("Language");
  var choices=(Array)settings.GetType().GetMethod("GetLanguages").Invoke(settings,null);
  if (choices.Length != localeIds.Length+1) throw new Exception("Incomplete language selector");
  var source=Activator.CreateInstance(bundled,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{settings,"en-GB"},null);
  foreach(var choice in new List<string>(localeIds) {"auto"}) {
   languageOption.SetValue(settings,choice,null);
   var selected=(IEnumerable<KeyValuePair<string,string>>)bundled.GetMethod("ReadEntries").Invoke(source,new object[]{null,null});
   var marker=new Dictionary<string,string>();foreach(var kv in selected)marker.Add(kv.Key,kv.Value);
   var expected=choice=="auto" || choice=="en-US" ? "en" : choice=="ko-KR" ? "ko" : choice;
   if(marker["RSIK.Menu.Language"]!=expected)throw new Exception("Wrong language override for "+choice);
  }
  var resolve=bundled.GetMethod("Resolve",BindingFlags.NonPublic|BindingFlags.Static);
  foreach(var alias in new Dictionary<string,string>{{"ar_EG","arz-EG"},{"zh-TW","zh-HANT"},{"zh-CN","zh-HANS"},{"vi","vi-VN"},{"zz","en-US"}})
   if((string)resolve.Invoke(null,new object[]{"auto",alias.Key})!=alias.Value)throw new Exception("Wrong locale alias: "+alias.Key);
  Console.WriteLine("PASS: all language overrides, automatic mode and locale aliases");
  if(bundled!=null)foreach(var language in (string[])bundled.GetField("Languages",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null)){
   var locale=Activator.CreateInstance(bundled,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{settings,language},null);
   var entries=(IEnumerable<KeyValuePair<string,string>>)bundled.GetMethod("ReadEntries").Invoke(locale,new object[]{null,null});
   var d=new SortedDictionary<string,string>();foreach(var kv in entries)d.Add(kv.Key,kv.Value);
   File.WriteAllText(Path.Combine(args[2],language+".json"),new JavaScriptSerializer().Serialize(d),new UTF8Encoding(false));
   Console.WriteLine(language+": "+d.Count+" native entries");
  }
 }
}
