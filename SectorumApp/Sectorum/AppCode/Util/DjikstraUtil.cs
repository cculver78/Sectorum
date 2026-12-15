using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sectorum.Util
{
    class DijkstraUtil
    {
        private DjGraph graph;

        public DijkstraUtil()
        {
            graph = new DjGraph();                    
        }

        public void AddNode(DjNode n)
        {
            graph.Add(n);
        }

        public List<DjNode> GetNodes()
        {
            return graph.GetNodes();
        }

        public int GetNodeCount()
        {
            return graph.GetCount();
        }

        public int GetShortestPath(DjNode source, DjNode destination)
        {
            DjDistanceCalculator calc = new DjDistanceCalculator(graph);
            return calc.GetShortestPath(source, destination);
        }
    }

    public class DjDistanceCalculator
    {
        Dictionary<DjNode, int> Distances;
        Dictionary<DjNode, DjNode> Routes;
        DjGraph graph;
        List<DjNode> AllNodes;

        public DjDistanceCalculator(DjGraph g)
        {
            this.graph = g;
            this.AllNodes = g.GetNodes();
            Distances = SetDistances();
            Routes = SetRoutes();
        }

        public int GetShortestPath(DjNode Source, DjNode Destination)
        {
            Distances[Source] = 0;

            while (AllNodes.Count != 0)
            {
                DjNode LeastExpensiveNode = GetLeastExpensiveNode();
                ExamineConnections(LeastExpensiveNode);
                AllNodes.Remove(LeastExpensiveNode);
            }

            return Distances[Destination];
        }

        private void ExamineConnections(DjNode n)
        {
            foreach (var neighbor in n.Neighbors)
            {
                if (Distances[n] + neighbor.Value < Distances[neighbor.Key])
                {
                    Distances[neighbor.Key] = neighbor.Value + Distances[n];
                    Routes[neighbor.Key] = n;
                }
            }
        }

        private DjNode GetLeastExpensiveNode()
        {
            DjNode LeastExpensive = AllNodes.FirstOrDefault();

            foreach (var n in AllNodes)
            {
                if (Distances[n] < Distances[LeastExpensive])
                    LeastExpensive = n;
            }

            return LeastExpensive;
        }

        private Dictionary<DjNode, int> SetDistances()
        {
            Dictionary<DjNode, int> Distances = new Dictionary<DjNode, int>();

            foreach (DjNode n in graph.GetNodes())
            {
                Distances.Add(n, int.MaxValue);
            }
            return Distances;
        }

        private Dictionary<DjNode, DjNode> SetRoutes()
        {
            Dictionary<DjNode, DjNode> Routes = new Dictionary<DjNode, DjNode>();

            foreach (DjNode n in graph.GetNodes())
            {
                Routes.Add(n, null);
            }
            return Routes;
        }
    }

    public class DjNode
    {
        public string Name { get; }
        public Dictionary<DjNode, int> Neighbors { get; }

        public DjNode(string nodeName)
        {
            this.Name = nodeName;
            Neighbors = new Dictionary<DjNode, int>();
        }

        public void AddNeighbour(DjNode n, int cost)
        {
            Neighbors.Add(n, cost);
        }
    }

    public class DjGraph
    {
        private List<DjNode> Nodes;

        public DjGraph()
        {
            Nodes = new List<DjNode>();
        }

        public void Add(DjNode n)
        {
            Nodes.Add(n);
        }

        public void Remove(DjNode n)
        {
            Nodes.Remove(n);
        }

        public List<DjNode> GetNodes()
        {
            return Nodes.ToList();
        }

        public int GetCount()
        {
            return Nodes.Count;
        }
    }
}