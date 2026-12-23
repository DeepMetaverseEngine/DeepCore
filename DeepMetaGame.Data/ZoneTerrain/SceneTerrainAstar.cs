using DeepCore;
using DeepCore.Astar;
using DeepCore.Concurrent;
using DeepCore.Geometry;
using DeepCore.Geometry.Terrain;
using DeepCore.IO;
using DeepCore.Space;
using DeepCore.XCSV;
using DeepMetaGame.Data.Template;
using DeepMetaGame.Data.ZoneEditor;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DeepMetaGame.Data.ZoneGeometry.Terrain
{
    //-----------------------------------------------------------------------------------------
    public class SceneTerrainAstar : Astar<SceneTerrainMapNode, SceneTerrainWayPoint>
    {
        public readonly SceneTerrainMap terrain3D;
        public readonly TerrainSceneGraph graph;
        private List<int> close_area_count;
        private ITempMapNode[,] nodes;
        new public IAstarGraph<SceneTerrainMapNode> SceneGraph { get => graph; }
        //-------------------------------------------------------------------------------
        public SceneTerrainAstar(SceneTerrainMap meta)
        {
            this.terrain3D = meta;
            this.graph = new TerrainSceneGraph(this, meta);
            this.close_area_count = base.InitCloseArea(this.graph, null);
            this.InitMetas();
        }
        protected override void Disposing()
        {
            base.Disposing();
        }
        public void CombineMesh(Triangles trangles, float weight)
        {

        }
        public ITerrainAstar CreatePathFinder()
        {
            return new TerrainTerrainAstar(this);
        }

        //-------------------------------------------------------------------------------
        #region FindPathByLayer
        internal int GetCloseAreaCount(int closeAreaIndex)
        {
            return close_area_count[closeAreaIndex];
        }
        public SceneTerrainMapNode GetMapNode(SceneTerrainLayer src)
        {
            return graph.GetMapNode(src.X, src.Y);
        }
        public override SceneTerrainWayPoint GenWayPoint(SceneTerrainMapNode node)
        {
            return new SceneTerrainWayPoint(node);
        }
        //-------------------------------------------------------------------------------
        public ITerrainWayPoint FindPathByPos(Vector3 src, Vector3 dst, FindPathParams args = null)
        {
            // Truncating a negative fractional cell index would map it to cell zero.
            bool Inside(Vector3 p) => p.X >= 0 && p.X < terrain3D.TotalSizeX &&
                                      p.Y >= 0 && p.Y < terrain3D.TotalSizeY;
            if (!Inside(src) || !Inside(dst)) return null;
            var srcL = terrain3D.GetVoxelLayerByPos(src);
            var dstL = terrain3D.GetVoxelLayerByPos(dst);
            if (srcL is SceneTerrainLayer srcLL && dstL is SceneTerrainLayer dstLL)
            {
                return FindPathByLayer(srcLL, dstLL, args);
            }
            return null;
        }
        public ITerrainWayPoint FindPathByLayer(SceneTerrainLayer src, SceneTerrainLayer dst, FindPathParams args = null)
        {
            if (src == null) return null;
            if (dst == null) return null;
            var srcN = graph.GetMapNode(src.X, src.Y);
            if (srcN == null) return null;
            var dstN = graph.GetMapNode(dst.X, dst.Y);
            if (dstN == null) return null;
            return base.FindPath(srcN, dstN, args);
        }
        public ITerrainWayPoint FindPathByLayerPos(SceneTerrainLayer src, Vector3 srcP, Vector3 dstP, FindPathParams args = null)
        {
            return FindPathByPos(srcP, dstP, args);
        }
        public ITerrainWayPoint FindPathByLayerPos(SceneTerrainLayer src, Vector3 srcP, SceneTerrainLayer dst, Vector3 dstP, FindPathParams args = null)
        {
            return FindPathByLayer(src, dst, args);
        }
        protected override SceneTerrainWayPoint FindPathInternal(ITempMapNode src_node, ITempMapNode dst_node, FindPathParams args)
        {
            var srcN = (SceneTerrainMapNode)src_node.MapNode;
            var dstN = (SceneTerrainMapNode)dst_node.MapNode;
            // A direct path must be an actual graph edge. TryGetNextNode takes
            // relative offsets, so passing absolute coordinates can skip walls.
            if (srcN.ForEachNext(dstN, static (next, target) => next == target))
            {
                if (args?.TestCross != null && !args.TestCross(srcN, dstN)) return null;
                var head = GenWayPoint(srcN);
                var tail = GenWayPoint(dstN);
                head.LinkNext(tail);
                return head;
            }
            lock (this)
            {
                var path = base.FindPathInternal(src_node, dst_node, args);
                // Dynamic blockers can disconnect cells in the same static area.
                // The shared search returns a partial path when it runs out of
                // candidates. A terrain route is valid only if it reaches dstN.
                return path?.Tail.Node == dstN ? path : null;
            }
        }

        //-----------------------------------------------------------------------------------------
        /// <summary>
        /// 共享MapNode内存，只缓存TempMapNode
        /// </summary>
        private void InitMetas()
        {
            this.nodes = new ITempMapNode[terrain3D.XCount, terrain3D.YCount];
            base.InitGraph(graph);
        }
        protected override void SetTempNode(IMapNode node, ITempMapNode temp)
        {
            var layer = (node as SceneTerrainMapNode).Layer;
            nodes[layer.X, layer.Y] = temp;
        }
        protected override ITempMapNode GetTempNode(IMapNode node)
        {
            var layer = (node as SceneTerrainMapNode).Layer;
            return nodes[layer.X, layer.Y];
        }
        #endregion
        //-----------------------------------------------------------------------------------------
        //-----------------------------------------------------------------------------------------
        public class TerrainSceneGraph : IAstarGraph<SceneTerrainMapNode>
        {
            private readonly SceneTerrainAstar astar;
            private readonly SceneTerrainMap terrain;
            private SceneTerrainMapNode[,] nodes;
            public SceneTerrainMap Terrain3D { get => terrain; }
            public int TotalNodeCount { get; private set; }
            public TerrainSceneGraph(SceneTerrainAstar astar, SceneTerrainMap terrain)
            {
                this.astar = astar;
                this.terrain = terrain;
                this.Init(LoadNode);
            }
            internal void Init(Func<SceneTerrainLayer, SceneTerrainMapNode> genNode)
            {
                this.TotalNodeCount = 0;
                this.nodes = new SceneTerrainMapNode[terrain.XCount, terrain.YCount];
                for (int x = terrain.XCount - 1; x >= 0; --x)
                {
                    for (int y = terrain.YCount - 1; y >= 0; --y)
                    {
                        var layer = terrain.Matrix[x, y];
                        if (layer != null)
                        {
                            nodes[x, y] = genNode(layer);
                            if (nodes[x, y] != null) TotalNodeCount++;
                        }
                    }
                }
                {
                    var list = new List<SceneTerrainMapNode>(8);
                    this.ForEachNodes((this, list, Terrain3D), static (e, st) =>
                    {
                        st.list.Clear();
                        e.Layer.ForEachNextNodes(st, static (layer, st) =>
                        {
                            var tn = st.Item1.GetMapNode(layer.X, layer.Y);
                            if (tn != null)
                            {
                                st.list.Add(tn);
                            }
                        });
                        e.nexts = st.list.ToArray();
                    });
                }
            }
            internal SceneTerrainMapNode LoadNode(SceneTerrainLayer layer)
            {
                if (layer.Color != 0)
                {
                    var nc = layer.GetNextNodeCount();
                    layer.ForEachNextNodes((this, nc), static (next, st) =>
                    {
                        st.nc += next.GetNextNodeCount() - 1;
                    });
                    return new SceneTerrainMapNode(terrain, layer, TotalNodeCount, nc);
                }
                return null;
            }
            public void Dispose()
            {
                ForEachNodes(this, static (e, st) => e.Dispose());
            }
            public SceneTerrainMapNode GetMapNode(int x, int y)
            {
                return nodes[x, y];
            }
            public void ForEachNodes<ST>(ST st, Action<SceneTerrainMapNode, ST> action)
            {
                for (int x = terrain.XCount - 1; x >= 0; --x)
                {
                    for (int y = terrain.YCount - 1; y >= 0; --y)
                    {
                        var layer = nodes[x, y];
                        if (layer != null)
                        {
                            action(layer, st);
                        }
                    }
                }
            }

        }
        //-----------------------------------------------------------------------------------------
        public class TerrainTerrainAstar : ITerrainAstar
        {
            public readonly SceneTerrainAstar astar;
            private FindPathParams args;
            private HashSet<SceneTerrainMapNode> blocks = new HashSet<SceneTerrainMapNode>();
            public int FindPathStepLimit { get; set; }
            public TerrainTerrainAstar(SceneTerrainAstar astar)
            {
                this.astar = astar;
                this.args = new FindPathParams();
                this.args.TestCross = this.TestCross;
            }
            public ITerrainWayPoint FindPathByPos(Vector3 srcP, Vector3 dstP)
            {
                return astar.FindPathByPos(srcP, dstP, args);
            }
            public void ForEachNodes<ST>(ST st, Action<ITerrainMapNode, ST> action)
            {
                astar.graph.ForEachNodes((st, action), static (e, st) => st.action(e, st.st));
            }
            public ITerrainMapNode GetMapNode(SceneTerrainLayer src)
            {
                return astar.GetMapNode(src);
            }
            public ITerrainWayPoint GenWayPoint(ITerrainMapNode node)
            {
                return astar.GenWayPoint(node as SceneTerrainMapNode);
            }
            public ITerrainWayPoint FindPathByLayer(ITerrainLayer src, ITerrainLayer dst)
            {
                return astar.FindPathByLayer(src as SceneTerrainLayer, dst as SceneTerrainLayer, args);
            }
            public ITerrainWayPoint FindPathByLayerPos(ITerrainLayer src, Vector3 srcP, Vector3 dstP)
            {
                return astar.FindPathByLayerPos(src as SceneTerrainLayer, srcP, dstP, args);
            }
            public ITerrainWayPoint FindPathByLayerPos(ITerrainLayer src, Vector3 srcP, ITerrainLayer dst, Vector3 dstP)
            {
                return astar.FindPathByLayerPos(src as SceneTerrainLayer, srcP, dst as SceneTerrainLayer, dstP, args);
            }
            public ITerrainWayPoint FindPathByLayer(SceneTerrainLayer src, SceneTerrainLayer dst)
            {
                return astar.FindPathByLayer(src, dst, args);
            }
            public ITerrainWayPoint FindPathByLayerPos(SceneTerrainLayer src, Vector3 srcP, SceneTerrainLayer dst, Vector3 dstP)
            {
                return astar.FindPathByLayerPos(src, srcP, dst, dstP, args);
            }

            public bool FillMapBlockByShape(IShape shape, bool block)
            {
                if (block)
                {
                    return astar.terrain3D.ForEachByShape(shape, this, static (st, layer) =>
                    {
                        var mapnode = st.astar.GetMapNode(layer);
                        if (mapnode != null)
                        {
                            st.blocks.Add(mapnode);
                        }
                        return false;
                    });
                }
                else
                {
                    return astar.terrain3D.ForEachByShape(shape, this, static (st, layer) =>
                    {
                        var mapnode = st.astar.GetMapNode(layer);
                        if (mapnode != null)
                        {
                            st.blocks.Remove(mapnode);
                        }
                        return false;
                    });
                }
            }
            public IEnumerable<ITerrainMapNode> GetBlockMapNodes()
            {
                return blocks;
            }
            public bool GetMapBlockByPos(Vector3 srcP, out ITerrainMapNode mapnode)
            {
                var srcL = astar.terrain3D.GetVoxelLayerByPos(srcP);
                if (srcL is SceneTerrainLayer srcLL)
                {
                    mapnode = astar.GetMapNode(srcLL);
                    if (mapnode is SceneTerrainMapNode vnode)
                    {
                        return true;
                    }
                }
                mapnode = null;
                return false;
            }
            public bool IsMapNodeBlock(ITerrainMapNode mapnode)
            {
                if (mapnode is SceneTerrainMapNode vnode)
                {
                    return blocks.Contains(vnode);
                }
                return false;
            }
            public bool TestCross(IMapNode src, IMapNode dst)
            {
                if (src is SceneTerrainMapNode snode)
                {
                    if (blocks.Contains(snode)) { return false; }
                }
                if (dst is SceneTerrainMapNode dnode)
                {
                    if (blocks.Contains(dnode)) { return false; }
                }
                return true;
            }
            public void Dispose()
            {
                blocks.Clear();
            }
        }
    }

    //-----------------------------------------------------------------------------------------
    public class SceneTerrainMapNode : IMapNode, ITerrainMapNode
    {
        public readonly SceneTerrainLayer Layer;
        internal readonly int nodeIndex;
        internal int areaLinkValue;
        internal SceneTerrainMapNode[] nexts;
        internal float weight = 1;
        public float Height { get => Layer.Height; }
        public Vector3 Position { get => Layer.UpwardCenterPos; }
        public override int NextCount => nexts.Length;
        public override int CloseAreaIndex
        {
            get => this.areaLinkValue;
            protected set { areaLinkValue = value; }
        }
        public override object Tag { get; set; }
        public float Weight
        {
            get => weight;
            set { this.weight = value; }
        }
        public bool HasWeight { get => weight > 1; }
        //public Rectangle Range => new Rectangle(Layer.X, Layer.Y, 1, 1);

        public SceneTerrainMapNode(SceneTerrainMap terrain, SceneTerrainLayer layer, int index, float weight)
        {
            this.nodeIndex = index;
            this.Layer = layer;
            this.weight = weight;
        }
        public SceneTerrainMapNode(SceneTerrainMap terrain, SceneTerrainMapNode input)
        {
            this.nodeIndex = input.nodeIndex;
            this.Layer = input.Layer;
            this.areaLinkValue = input.areaLinkValue;
            this.weight = input.weight;
        }
        public override void Dispose() { }
        public override bool TestCross(IMapNode other)
        {
            return true;
        }
        public override float GetFatherG(IMapNode target)
        {
            var tt = target as SceneTerrainMapNode;
            var d = Vector3.Distance(Position, tt.Position);
            return d / weight;
        }
        public override float GetTargetH(IMapNode father)
        {
            var ft = father as SceneTerrainMapNode;
            var d = Vector3.Distance(Position, ft.Position);
            return d / weight;
        }
        public override bool ForEachNext<ST>(ST st, BreakPredicate<IMapNode, ST> action)
        {
            foreach (var node in nexts)
            {
                if (action(node, st)) return true;
            }
            return false;
        }
        public void ForEachNextLinks<ST>(ST st, Action<ITerrainMapNode, SceneTerrainLayer, SceneTerrainLayer, ST> action)
        {
            foreach (var next in nexts)
            {
                action(next, this.Layer, next.Layer, st);
            }
        }

    }

    //-----------------------------------------------------------------------------------------
    public class SceneTerrainWayPoint : IWayPoint<SceneTerrainMapNode, SceneTerrainWayPoint>, ITerrainWayPoint
    {
        public Vector3 Position { get; set; }
        public SceneTerrainLayer Layer { get => Node.Layer; }
        //public Rectangle Range { get => Node.Range; }
        public float TotalDistance => this.GetTotalDistance();
        internal SceneTerrainWayPoint(SceneTerrainMapNode map_node) : base(map_node)
        {
            this.Position = base.Node.Position;
        }
        public override bool PosEquals(SceneTerrainWayPoint w)
        {
            return this.Position == w.Position;
        }
        public virtual float GetTotalDistance()
        {
            float ret = 0;
            var cur = this;
            while (cur != null)
            {
                var nex = cur.Next;
                if (cur != null && nex != null)
                {
                    ret += Vector3.Distance(cur.Position, nex.Position);
                }
                cur = nex;
            }
            return ret;
        }
        ITerrainWayPoint ITerrainWayPoint.Next => this.Next;
        bool ITerrainWayPoint.PosEquals(ITerrainWayPoint o)
        {
            return this.PosEquals(o as SceneTerrainWayPoint);
        }
        void ITerrainWayPoint.LinkNext(ITerrainWayPoint n)
        {
            this.LinkNext(n as SceneTerrainWayPoint);
        }
        IEnumerator<ITerrainWayPoint> IEnumerable<ITerrainWayPoint>.GetEnumerator()
        {
            return new WayPointIterator<ITerrainWayPoint>(this);
        }

    }
    //-----------------------------------------------------------------------------------------
    //------------------------------------------------------------------------------------------------------------------------------------

    //------------------------------------------------------------------------------------------------------------------------------------
}
