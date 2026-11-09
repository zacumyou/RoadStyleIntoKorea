using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
namespace RoadStyleIntoKorea {
 internal static class AtlasProof {
  internal static void Validate(byte[] data){if(data==null||data.Length!=64)throw new InvalidDataException("atlas digest length");foreach(byte c in data)if(!(c>=48&&c<=57||c>=65&&c<=70))throw new InvalidDataException("atlas digest");}
  internal static string Key(string source,string pattern,int style,string game){return Digest(Encoding.UTF8.GetBytes("native-atlas-v2|8192|2048|RGBA32|sRGB|mips|alpha-original|tile=.32763671875,2,4|"+game+"|"+style+"|"+source+"|"+pattern));}
  internal static string Digest(byte[] data){using(var sha=SHA256.Create())return Hex(sha.ComputeHash(data));}
  internal static string Hex(byte[] hash)=>BitConverter.ToString(hash).Replace("-","");
  internal static bool Matches(byte[] proof,string hash){if(hash==null)return false;try{Validate(proof);return Encoding.ASCII.GetString(proof)==hash;}catch{return false;}}
 }
 // Only an already opened, exclusively owned stream enters this worker.
 // No AssetDatabase, Texture, EntityManager or other Unity API runs here.
 internal sealed class StreamDigest:IDisposable {
  int disposed;
  readonly CancellationTokenSource cancel=new CancellationTokenSource();
  internal readonly Task<string> Result;
  internal StreamDigest(Stream stream){var token=cancel.Token;Result=Task.Run(()=>Compute(stream,token));}
  internal static string Compute(Stream stream,CancellationToken token){
   using(stream)using(var sha=SHA256.Create()){
    var buffer=new byte[256*1024];long total=0;int n;
    while(true){token.ThrowIfCancellationRequested();n=stream.Read(buffer,0,buffer.Length);if(n==0)break;
     total+=n;if(total>512L*1024*1024)throw new InvalidDataException("atlas input too large");sha.TransformBlock(buffer,0,n,buffer,0);
    }
    if(total==0)throw new InvalidDataException("empty atlas input");
    sha.TransformFinalBlock(buffer,0,0);return AtlasProof.Hex(sha.Hash);
   }
  }
  public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;cancel.Cancel();Result.ContinueWith(t=>{if(t.IsFaulted){var observed=t.Exception;}cancel.Dispose();},TaskScheduler.Default);}
 }
}
