using System;
using System.Collections.Generic;
using Colossal.Mathematics;
using Colossal.Serialization.Entities;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {
 [InternalBufferCapacity(0)] public struct NodeSideRoadChoice:IBufferElementData,ISerializable {
  public bool Start,Right,Joined;public float T,Width;
  public void Serialize<TWriter>(TWriter w) where TWriter:IWriter {w.Write(Joined?2:1);w.Write(Start);w.Write(Right);w.Write(T);w.Write(Width);}
  public void Deserialize<TReader>(TReader r) where TReader:IReader {r.Read(out int v);r.Read(out Start);r.Read(out Right);r.Read(out T);r.Read(out Width);Joined=v==2;if((v!=1&&v!=2)||!math.isfinite(T)||!math.isfinite(Width)||T<0||T>1||Width<3||Width>12)Width=0;}
 }
}
