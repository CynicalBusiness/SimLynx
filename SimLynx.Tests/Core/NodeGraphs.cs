using System.Collections.Generic;
using System.Linq;
using SimLynx.Core;
using SimLynx.Core.NodeGraphs;
using SimLynx.Simulation.ComponentModel.Schema;

namespace SimLynx.Tests.Core;

public class NodeGraphs
{
    /// <summary>
    /// Minimal tree for selector tests:
    /// <code>
    /// 0
    /// ├─ 1
    /// │  └─ 3
    /// └─ 2
    /// </code>
    /// </summary>
    private sealed class TestTree : ITreeGraph
    {
        private static readonly int[] parents = [-1, 0, 0, 1];

        public GraphAddress Origin => At(0);

        public GraphAddress At(int value) => new(this, value);

        public IEnumerable<GraphAddress> GetAll() => Enumerable.Range(0, parents.Length).Select(At);

        public bool TryGetParent(GraphAddress origin, out GraphAddress parent)
        {
            origin.ThrowIfForeign(this);
            var p = parents[origin.Value];
            parent = p < 0 ? GraphAddress.Invalid : At(p);
            return p >= 0;
        }

        public IEnumerable<GraphAddress> GetChildren(GraphAddress origin)
        {
            origin.ThrowIfForeign(this);
            return Enumerable.Range(0, parents.Length).Where(i => parents[i] == origin.Value).Select(At);
        }
    }

    private readonly TestTree tree = new();

    [Fact]
    public void SiblingSelector_SelectsOtherChildrenOfParent()
    {
        Assert.Equal([tree.At(2)], SiblingSelector.Instance.Select(tree.At(1)));
        Assert.Empty(SiblingSelector.Instance.Select(tree.At(3)));
        Assert.Empty(SiblingSelector.Instance.Select(tree.Origin));
    }

    [Fact]
    public void SiblingSelector_JITEdgesAttachToParent()
    {
        Assert.Equal([tree.At(0)], SiblingSelector.Instance.SelectJITEdges(tree.At(1)));
        Assert.Equal([tree.At(1)], SiblingSelector.Instance.SelectJITEdges(tree.At(3)));
        Assert.Empty(SiblingSelector.Instance.SelectJITEdges(tree.Origin));
    }

    [Fact]
    public void ConnectedSelector_SelectsChildrenAndAttachesJITEdgesToOrigin()
    {
        Assert.Equal([tree.At(1), tree.At(2)], ConnectedSelector.Instance.Select(tree.Origin));
        Assert.Equal([tree.At(1)], ConnectedSelector.Instance.SelectJITEdges(tree.At(1)));
    }

    [Fact]
    public void DependencyBuilderExtensions_ApplyMatchingSelectors()
    {
        Assert.Same(ParentSelector.Instance, Applied(b => b.FromParent()));
        Assert.Same(AncestorsSelector.Instance, Applied(b => b.FromParents()));
        Assert.Same(ConnectedSelector.Instance, Applied(b => b.FromChildren()));
        Assert.Same(SiblingSelector.Instance, Applied(b => b.FromSiblings()));

        static IGraphSelector Applied(System.Action<IComponentDependencyBuilder<object>> configure)
        {
            var builder = new RecordingDependencyBuilder();
            configure(builder);
            return Assert.Single(builder.Selectors);
        }
    }

    private sealed class RecordingDependencyBuilder : IComponentDependencyBuilder<object>
    {
        public List<IGraphSelector> Selectors { get; } = [];

        public IComponentDependencyBuilder<object> From(IGraphSelector selector)
        {
            Selectors.Add(selector);
            return this;
        }

        public IComponentDependencyBuilder<object> WithMode(
            System.Func<DependencyResolutionModes, DependencyResolutionModes> modesFunc
        ) => this;
    }
}
