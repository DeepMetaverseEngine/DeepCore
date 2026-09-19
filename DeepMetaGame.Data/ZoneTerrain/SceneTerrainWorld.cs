using DeepCore;
using DeepCore.Geometry;
using DeepCore.Geometry.Terrain;
using DeepMetaGame.Data.Template;
using DeepMetaGame.Data.ZoneEditor;

namespace DeepMetaGame.Data.ZoneGeometry.Terrain
{

    public class SceneTerrainWorld : Disposable, ITerrainWorld
    {
        public readonly SceneTerrainMap map;
        public readonly SceneTerrainAstar astar;
        public SceneTerrainWorld(SceneData data, TemplateManager templates)
        {
            this.map = new SceneTerrainMap(data, templates);
            this.astar = new SceneTerrainAstar(map);
            this.PathFinder = astar.CreatePathFinder();
        }
        public ITerrain Terrain => map;
        public ITerrainAstar PathFinder { get; }
        public ITerrainAgent CreateAgent()
        {
            return new SceneTerrainAgent();
        }
        public ITerrainAgent CreateAgent(Vector3 pos)
        {
            return new SceneTerrainAgent(pos);
        }
        public ITerrainAgent CreateAgent(ITerrainLayer pos)
        {
            return new SceneTerrainAgent(pos as SceneTerrainLayer);
        }
        protected override void Disposing()
        {
        }
    }
}
