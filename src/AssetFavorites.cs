using System.Collections.Generic;
using Newtonsoft.Json;

namespace RoadStyleIntoKorea {
 // One settings entry for all cities. Only a click changes it. Do not prune
 // temporarily unavailable prefabs when a catalog loads or a playset changes.
 internal sealed class AssetFavorites {
  public bool Only;
  public HashSet<string> Ids=new HashSet<string>();
  internal static string Toggle(string saved,string group,string id){
   switch(group){
    case "parallel":case "panel":case "aux":case "paving":case "surface":
    case "speed":case "symbol":case "text":break;
    default:return saved;
   }
   if(id==null)return saved;
   var groups=JsonConvert.DeserializeObject<Dictionary<string,AssetFavorites>>(saved??"{}")??new Dictionary<string,AssetFavorites>();
   if(!groups.TryGetValue(group,out var entry)||entry==null)groups[group]=entry=new AssetFavorites();
   if(entry.Ids==null)entry.Ids=new HashSet<string>();
   // The empty id toggles the filter, never a prefab.
   if(id.Length==0)entry.Only=!entry.Only;
   else if(!entry.Ids.Add(id))entry.Ids.Remove(id);
   return JsonConvert.SerializeObject(groups);
  }
 }
}
