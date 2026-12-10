using System;
using System.Collections.Generic;
using System.Globalization;

namespace RoadStyleIntoKorea {
 internal sealed class CityRestoreHints {
  const float Period=7f, VisibleSeconds=3.5f;
  float next,hideAt;
  int last=-1;
  string[] original,shown;
  internal void Begin(float now){next=now+Period;last=-1;}
  internal string[] Restore(string[] current){
   var result=shown!=null&&ReferenceEquals(shown,current)?original:current;
   shown=original=null;
   return result;
  }
  internal string[] Tick(float now,string[] current,int done,int total){
   if(shown!=null){
    if(!ReferenceEquals(current,shown)||now>=hideAt||total<=0)return Restore(current);
    return current;
   }
   if(now<next||total<=0)return current;
   next=now+Period;
   int bucket=done>=total?100:(int)(Math.Max(0,done)*20L/total)*5;
   if(bucket==last)return current;
   last=bucket;
   string key=Key(bucket);
   original=current;
   shown=new string[Math.Max(1,current?.Length??0)];
   for(int i=0;i<shown.Length;i++)shown[i]=key;
   hideAt=now+VisibleSeconds;
   return shown;
  }
  static string Key(int bucket)=>"RSIK.Loading.Hint."+bucket.ToString(CultureInfo.InvariantCulture);
  internal static void AddTranslations(Dictionary<string,string> entries,string locale){
   var words=Labels[locale];
   for(int i=0;i<100;i+=5)entries[Key(i)]=words.Item1+" · "+i.ToString(CultureInfo.InvariantCulture)+"%";
   entries[Key(100)]=words.Item2;
  }
  static readonly Dictionary<string,(string,string)> Labels=new Dictionary<string,(string,string)>{
   {"ko-KR",("도로 스타일 복원 중","도로 스타일 마무리 중")},
   {"en-US",("Restoring road styles","Finishing road styles")},
   {"ja-JP",("道路スタイルを復元中","道路スタイルの仕上げ中")},
   {"zh-HANS",("正在恢复道路样式","正在完成道路样式恢复")},
   {"zh-HANT",("正在還原道路樣式","正在完成道路樣式還原")},
   {"de-DE",("Straßenstile werden wiederhergestellt","Straßenstile werden fertiggestellt")},
   {"es-ES",("Restaurando estilos de carretera","Finalizando los estilos de carretera")},
   {"fr-FR",("Restauration des styles de route","Finalisation des styles de route")},
   {"it-IT",("Ripristino degli stili stradali","Completamento degli stili stradali")},
   {"pt-BR",("Restaurando estilos de vias","Finalizando os estilos de vias")},
   {"pl-PL",("Przywracanie stylów dróg","Kończenie przywracania stylów dróg")},
   {"ru-RU",("Восстановление оформления дорог","Завершение оформления дорог")},
   {"ar-SA",("جارٍ استعادة أنماط الطرق","جارٍ إكمال استعادة أنماط الطرق")},
   {"arz-EG",("جاري استرجاع أشكال الطرق","جاري إنهاء استرجاع أشكال الطرق")},
   {"bn-BD",("রাস্তার শৈলী পুনরুদ্ধার হচ্ছে","রাস্তার শৈলী পুনরুদ্ধার শেষ হচ্ছে")},
   {"ha-NG",("Ana maido da tsarin hanyoyi","Ana kammala maido da tsarin hanyoyi")},
   {"hi-IN",("सड़क की शैलियाँ बहाल हो रही हैं","सड़क की शैलियों की बहाली पूरी हो रही है")},
   {"id-ID",("Memulihkan gaya jalan","Menyelesaikan pemulihan gaya jalan")},
   {"mr-IN",("रस्त्यांच्या शैली पुनर्संचयित होत आहेत","रस्त्यांच्या शैलींची पुनर्स्थापना पूर्ण होत आहे")},
   {"pcm-NG",("Dey bring road styles back","Dey finish to bring road styles back")},
   {"sw-KE",("Inarejesha mitindo ya barabara","Inakamilisha urejeshaji wa mitindo ya barabara")},
   {"te-IN",("రహదారి శైలులను పునరుద్ధరిస్తోంది","రహదారి శైలుల పునరుద్ధరణ పూర్తవుతోంది")},
   {"ur-PK",("سڑکوں کے انداز بحال ہو رہے ہیں","سڑکوں کے انداز کی بحالی مکمل ہو رہی ہے")},
   {"vi-VN",("Đang khôi phục kiểu đường","Đang hoàn tất khôi phục kiểu đường")}
  };
 }
}
