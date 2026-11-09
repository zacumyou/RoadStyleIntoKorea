using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea
{
    public partial class StyleSystem
    {
        readonly SidewalkMaskCache sidewalkMaskCache=new SidewalkMaskCache();
        void AddNativeSidewalkMask(SidewalkFootprint result,Entity cp,Segment first,Segment second,float origin,float width,bool node,NodeSurfaceSync sync=default)
        {
            if(width<=.01f||!EntityManager.HasBuffer<NetCompositionPiece>(cp))return;
            foreach(var piece in EntityManager.GetBuffer<NetCompositionPiece>(cp,true))
            {
                if(PavingPolicy.Kind(PieceName(piece.m_Piece))!=1||
                    (piece.m_SectionFlags&(NetSectionFlags.Hidden|NetSectionFlags.HiddenSurface|NetSectionFlags.Underground|NetSectionFlags.Overhead))!=0||
                    (piece.m_PieceFlags&(NetPieceFlags.Side|NetPieceFlags.Bottom))!=0)continue;
                var template=NativePavingTemplate(piece.m_Piece);
                if(template==null){continue;}
                var offset=piece.m_Offset;offset.x-=origin+width*.5f;
                var sign=new float2((piece.m_SectionFlags&NetSectionFlags.Invert)!=0?1:-1,(piece.m_SectionFlags&NetSectionFlags.FlipMesh)!=0?1:-1);
                if((piece.m_SectionFlags&NetSectionFlags.HalfLength)!=0){sign.y*=2;offset.z+=piece.m_Size.z*.5f;}
                using(TestTrace.Measure("Analysis.NativeSidewalkMask")){
                    var mask=sidewalkMaskCache.Get(template.Vertices,template.AllIndices,template.Rims,offset,sign,piece.m_Size.z,width,
                        first.m_Left,first.m_Right,second.m_Left,second.m_Right,node,sync,out bool hit);
                    TestTrace.Count(hit?"analysis.maskHit":"analysis.maskMiss");
                    result.AppendCopy(mask);
                }
            }
        }
    }
}
