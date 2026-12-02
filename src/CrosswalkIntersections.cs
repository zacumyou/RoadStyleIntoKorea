using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
    internal partial struct CrosswalkIntersections {
        // Numeric inputs only. A changed control point, crossing position or tangent must miss.
        // A collision only evicts a result. No road, lane or ECS data is retained.
        struct Entry {
            internal Bezier4x3 Boundary;
            internal float3 Mid, Axis;
            internal float Lo, Hi;
            internal bool Valid, EvictSecond;

            internal bool Matches(Bezier4x3 curve,float3 mid,float3 axis) =>
                Valid && Same(Mid,mid) && Same(Axis,axis) && Same(Boundary.a,curve.a) &&
                Same(Boundary.d,curve.d) && Same(Boundary.b,curve.b) && Same(Boundary.c,curve.c);
            static bool Same(float3 a,float3 b) => math.all(math.asuint(a)==math.asuint(b));
        }
        const int Capacity=64;
        [System.ThreadStatic] static Entry[] recent;
        // Omitted when neither local diagnostics nor the offline lookup counter is built.
        static partial void ObserveLookup(int slot,bool hit);
        readonly float3 mid, axis, normal;
        internal float Lo, Hi;

        internal CrosswalkIntersections(float3 mid, float3 axis) {
            this.mid=mid;
            this.axis=axis;
            normal=Geometry.Left(axis);
            Lo=float.PositiveInfinity;
            Hi=float.NegativeInfinity;
        }

        // Fixed sampling grid. Preserve the coefficient and summation order of Geometry.Position.
        static readonly float4[] grid=BuildGrid();
        static float4[] BuildGrid() {
            var grid=new float4[33];
            for(int i=0;i<grid.Length;i++) {
                float t=i/32f,u=1-t;
                grid[i]=new float4(u*u*u,3*u*u*t,3*u*t*t,t*t*t);
            }
            return grid;
        }

        internal void Include(Bezier4x3 boundary) {
            if(recent==null) recent=new Entry[Capacity];
            uint hash=math.hash(new uint3(math.hash(boundary.a),math.hash(boundary.d),math.hash(mid)));
            int first=2*(int)((hash^(hash>>16)) & (uint)(recent.Length/2-1));
            int slot=first;
            bool hit=recent[first].Matches(boundary,mid,axis);
            if(!hit) {
                hit=recent[first+1].Matches(boundary,mid,axis);
                if(hit || recent[first].EvictSecond) slot++;
            }
            ref var entry=ref recent[slot];
            ObserveLookup(slot,hit);
            if(hit) {
                recent[first].EvictSecond=slot==first;
                if(entry.Lo<=entry.Hi) {
                    Lo=math.min(Lo,entry.Lo);
                    Hi=math.max(Hi,entry.Hi);
                }
                return;
            }

            float low=float.PositiveInfinity, high=float.NegativeInfinity;
            bool cacheable=true;
            Scan(boundary,ref low,ref high,ref cacheable);
            entry=new Entry { Boundary=boundary, Mid=mid, Axis=axis, Lo=low, Hi=high, Valid=cacheable };
            recent[first].EvictSecond=slot==first;
        }

        float GridDistance(Bezier4x3 c,int index) {
            float4 w=grid[index];
            return math.dot(w.x*c.a+w.y*c.b+w.z*c.c+w.w*c.d-mid,normal);
        }

        void LimitSearch(Bezier4x3 c,ref int first,ref int end) {
            // On the i/32 grid, the Bernstein weights are exact dyadic fractions.
            // The guard covers both world-position and plane-projection rounding.
            float3 magnitude=math.max(math.abs(mid),math.max(math.max(math.abs(c.a),math.abs(c.b)),
                math.max(math.abs(c.c),math.abs(c.d))));
            float scale=math.cmax(magnitude);
            if(!(scale<1e20f)) return;
            float guard=(scale+1f)*1e-5f;
            float4 side=new float4(math.dot(c.a-mid,normal),math.dot(c.b-mid,normal),
                math.dot(c.c-mid,normal),math.dot(c.d-mid,normal));
            if(math.all(side>guard) || math.all(side < -guard)) {
                // All four control points are strictly on the same side of the plane.
                end=0;return;
            }
            // The projected cubic derivative is a convex combination of three times
            // the adjacent control differences. With this margin the FLOAT grid
            // samples are strictly ordered too; flat or turning curves take the full scan.
            float3 delta=side.yzw-side.xyz;
            bool increasing=math.all(delta>32f*guard);
            if(!increasing && !math.all(delta < -32f*guard)) return;
            int a=0,b=32;
            while(b-a>1) {
                int i=(a+b)/2;
                float d=GridDistance(c,i);
                if(increasing ? d<0 : d>0) a=i; else b=i;
            }
            // The legacy product test can also accept a neighbouring interval if its
            // endpoint is zero or subnormal. Run the original test on both neighbours.
            first=math.max(0,a-1);
            end=math.min(32,b+1);
        }

        void Scan(Bezier4x3 boundary,ref float low,ref float high,ref bool cacheable) {
            int first=0,end=32;
            LimitSearch(boundary,ref first,ref end);
            if(first==end) return;
            float previous=GridDistance(boundary,first);
            for(int i=first;i<end;i++) {
                float a=i/32f, b=(i+1)/32f;
                float da=previous, db=GridDistance(boundary,i+1);
                previous=db;
                if(da*db>0 || math.abs(da-db)<.0001f) continue;
                for(int j=0;j<16;j++) {
                    float t=(a+b)*.5f, d=math.dot(Geometry.Position(boundary,t)-mid,normal);
                    if(da*d>0) { a=t; da=d; } else b=t;
                }
                float along=math.dot((Geometry.Position(boundary,(a+b)*.5f)-mid).xz,axis.xz)/math.lengthsq(axis.xz);
                Lo=math.min(Lo,along);
                Hi=math.max(Hi,along);
                low=math.min(low,along);
                high=math.max(high,along);
                cacheable &= math.isfinite(along);
            }
        }
    }
}
