using System;
using System.Collections.Generic;
using System.Linq;

namespace Qisit.Net;

// QisitOS transcendental DAG shell.
// The Standard Model is embedded as a graph; SAT is only an optional projection.
// collapse=false

public abstract record Expr
{
    private Expr() { }

    public sealed record Symbol(string Name) : Expr;
    public sealed record Exp(Expr Operand) : Expr;
    public sealed record Log(Expr Operand) : Expr;
    public sealed record Product(params Expr[] Operands) : Expr;
    public sealed record Sum(params Expr[] Operands) : Expr;
    public sealed record Complement(Expr Operand) : Expr;
    public sealed record PiResidue(Expr Operand) : Expr;
}

public static class X
{
    public static readonly Expr S = new Expr.Symbol("s");
    public static readonly Expr Pi = new Expr.Symbol("pi");
    public static Expr Exp(Expr x) => new Expr.Exp(x);
    public static Expr Log(Expr x) => new Expr.Log(x);
    public static Expr Mul(params Expr[] x) => new Expr.Product(x);
    public static Expr Add(params Expr[] x) => new Expr.Sum(x);
    public static Expr Complement(Expr x) => new Expr.Complement(x);
    public static Expr PiMod(Expr x) => new Expr.PiResidue(x);
}

public static class ExprFormat
{
    public static string Format(Expr x) => x switch
    {
        Expr.Symbol s => s.Name,
        Expr.Exp e => $"e^({Format(e.Operand)})",
        Expr.Log l => $"log({Format(l.Operand)})",
        Expr.Product p => string.Join(" ", p.Operands.Select(Format)),
        Expr.Sum s => "(" + string.Join(" + ", s.Operands.Select(Format)) + ")",
        Expr.Complement c => $"1-({Format(c.Operand)})",
        Expr.PiResidue p => $"pi mod ({Format(p.Operand)})",
        _ => throw new ArgumentOutOfRangeException(nameof(x))
    };
}

public enum BoundaryState { I, O }

public enum NodeKind
{
    Source, Exp, Log, Vortex, Vertex, Boundary, Phase,
    GaugeFactor, GaugeProduct, LieAlgebra, GaugeField, Generator,
    MatterRepresentation, Higgs, Yukawa, Electroweak, Electromagnetic,
    GitHead, Http, ConstraintProjection, Result
}

public enum EdgeKind
{
    Transform, Projection, Preserves, FactorOf, ActsOn, GeneratedBy,
    CoupledBy, RepresentationOf, BreaksTo, Provenance, Transport,
    ConstraintProjection, Readout
}

public readonly record struct NodeId(string Value)
{
    public override string ToString() => Value;
}

public sealed record DagNode(
    NodeId Id,
    NodeKind Kind,
    Expr? Coordinate = null,
    object? Payload = null);

public sealed record DagEdge(
    NodeId From,
    NodeId To,
    EdgeKind Kind,
    Expr? Coordinate = null,
    string? Label = null);

public sealed class QisitDag
{
    private readonly Dictionary<NodeId, DagNode> _nodes = new();
    private readonly List<DagEdge> _edges = new();

    public IReadOnlyCollection<DagNode> Nodes => _nodes.Values;
    public IReadOnlyList<DagEdge> Edges => _edges;

    public QisitDag Add(DagNode node)
    {
        if (!_nodes.TryAdd(node.Id, node))
            throw new InvalidOperationException($"Duplicate node: {node.Id}");
        return this;
    }

    public QisitDag Link(NodeId from, NodeId to, EdgeKind kind, Expr? coordinate = null, string? label = null)
    {
        if (!_nodes.ContainsKey(from) || !_nodes.ContainsKey(to))
            throw new InvalidOperationException("Both DAG endpoints must exist before linking.");

        // Maintain the DAG invariant while the structure is being built.
        // A new edge from -> to is illegal when to can already reach from.
        if (from == to || CanReach(to, from))
            throw new InvalidOperationException($"Edge {from} -> {to} would create a cycle.");

        _edges.Add(new DagEdge(from, to, kind, coordinate, label));
        return this;
    }

    public bool CanReach(NodeId from, NodeId to)
    {
        if (!_nodes.ContainsKey(from) || !_nodes.ContainsKey(to))
            return false;

        var seen = new HashSet<NodeId>();
        var stack = new Stack<NodeId>();
        stack.Push(from);

        while (stack.Count != 0)
        {
            NodeId current = stack.Pop();
            if (!seen.Add(current))
                continue;
            if (current == to)
                return true;

            foreach (NodeId child in _edges
                .Where(e => e.From == current)
                .Select(e => e.To))
            {
                stack.Push(child);
            }
        }

        return false;
    }

    public IEnumerable<DagNode> Parents(NodeId id) =>
        _edges.Where(e => e.To == id).Select(e => _nodes[e.From]);

    public IEnumerable<DagNode> Children(NodeId id) =>
        _edges.Where(e => e.From == id).Select(e => _nodes[e.To]);

    public void VerifyAcyclic()
    {
        var color = _nodes.Keys.ToDictionary(x => x, _ => 0);
        foreach (var id in _nodes.Keys)
            Visit(id);

        void Visit(NodeId id)
        {
            if (color[id] == 2) return;
            if (color[id] == 1) throw new InvalidOperationException($"Cycle detected at {id}");
            color[id] = 1;
            foreach (var child in _edges.Where(e => e.From == id).Select(e => e.To))
                Visit(child);
            color[id] = 2;
        }
    }
}

public enum GaugeSector { Color, Weak, Hypercharge }
public enum GaugeFamily { SU, U }

public sealed record GaugeFactor(
    GaugeSector Sector,
    GaugeFamily Family,
    string CanonicalName,
    Expr TranscendentalAddress,
    string LieAlgebra,
    string Coupling,
    string Field,
    string Generator);

public sealed record MatterRepresentation(
    string Name,
    string ColorRepresentation,
    string WeakRepresentation,
    string HyperchargeSymbol);

public static class StandardModel
{
    // Canonical physical identities remain explicit. The transcendental
    // expressions are addresses, not replacements for the group ranks.
    public static readonly GaugeFactor Color = new(
        GaugeSector.Color, GaugeFamily.SU, "SU(3)_C",
        X.Mul(X.S, X.Log(X.S)), "su(3)_C", "g_s", "G_mu", "T_C");

    public static readonly GaugeFactor Weak = new(
        GaugeSector.Weak, GaugeFamily.SU, "SU(2)_L",
        X.Complement(X.S), "su(2)_L", "g", "W_mu", "T_L");

    public static readonly GaugeFactor Hypercharge = new(
        GaugeSector.Hypercharge, GaugeFamily.U, "U(1)_Y",
        X.Exp(X.S), "u(1)_Y", "g_prime", "B_mu", "Y");

    public static readonly MatterRepresentation[] Matter =
    {
        new("Q_L", "fundamental", "doublet", "Y_Q"),
        new("u_R", "fundamental", "singlet", "Y_u"),
        new("d_R", "fundamental", "singlet", "Y_d"),
        new("L_L", "singlet", "doublet", "Y_L"),
        new("e_R", "singlet", "singlet", "Y_e"),
        new("Phi", "singlet", "doublet", "Y_Phi")
    };
}

public readonly record struct GitHead(string Reference)
{
    public const string Path = ".git/HEAD";
    public static GitHead FromBranch(string branch)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);
        return new($"ref: refs/heads/{branch}");
    }
}

public enum HttpMethodKind { Get, Post, Put, Patch, Delete, Head, Options }

public readonly record struct HttpTransport(
    string Host, string Resource, HttpMethodKind Method, GitHead Head)
{
    public string NormalizedResource =>
        string.IsNullOrWhiteSpace(Resource) ? "/" :
        Resource.StartsWith('/') ? Resource : "/" + Resource;
}

public static class QisitStandardModelDag
{
    public static QisitDag Build(string branch, string host, string resource)
    {
        var dag = new QisitDag();

        NodeId source = new("tx/source/s");
        NodeId exp = new("tx/exp");
        NodeId log = new("tx/log");
        NodeId vortex = new("tx/vortex");
        NodeId vertex = new("tx/vertex");
        NodeId boundary = new("tx/boundary");
        NodeId phase = new("tx/phase");

        dag.Add(new(source, NodeKind.Source, X.S))
           .Add(new(exp, NodeKind.Exp, X.Exp(X.S)))
           .Add(new(log, NodeKind.Log, X.Log(X.Exp(X.S))))
           .Add(new(vortex, NodeKind.Vortex, X.Mul(X.S, X.Log(X.S))))
           .Add(new(vertex, NodeKind.Vertex, X.Mul(X.S, X.Log(X.S))))
           .Add(new(boundary, NodeKind.Boundary, X.Complement(X.S), BoundaryState.I))
           .Add(new(phase, NodeKind.Phase, X.PiMod(X.Pi)));

        // This is a DAG, not a forced unary pipeline: source fans out and
        // multiple parents converge without cloning shared nodes.
        dag.Link(source, exp, EdgeKind.Transform)
           .Link(source, vortex, EdgeKind.Projection)
           .Link(exp, log, EdgeKind.Transform)
           .Link(log, vertex, EdgeKind.Projection)
           .Link(vortex, vertex, EdgeKind.Preserves)
           .Link(vertex, boundary, EdgeKind.Transform)
           .Link(boundary, phase, EdgeKind.Transform, X.PiMod(X.Pi));

        AddGauge(dag, phase);
        AddMatter(dag);
        AddElectroweak(dag);

        NodeId head = new("io/git/head");
        NodeId http = new("io/http");
        NodeId result = new("io/result");

        var gitHead = GitHead.FromBranch(branch);
        var transport = new HttpTransport(host, resource, HttpMethodKind.Get, gitHead);

        dag.Add(new(head, NodeKind.GitHead, Payload: gitHead))
           .Add(new(http, NodeKind.Http, Payload: transport))
           .Add(new(result, NodeKind.Result));

        // Git is a provenance side-input. Nothing in the model points back
        // into .git/HEAD, so Git ancestry cannot become a model feedback loop.
        dag.Link(head, http, EdgeKind.Provenance, label: GitHead.Path)
           .Link(phase, http, EdgeKind.Transport)
           .Link(new("sm/product"), http, EdgeKind.Transport)
           .Link(http, result, EdgeKind.Readout);

        dag.VerifyAcyclic();
        return dag;
    }

    private static void AddGauge(QisitDag dag, NodeId phase)
    {
        NodeId color = new("sm/gauge/color");
        NodeId weak = new("sm/gauge/weak");
        NodeId hyper = new("sm/gauge/hypercharge");
        NodeId product = new("sm/product");

        dag.Add(new(color, NodeKind.GaugeFactor, StandardModel.Color.TranscendentalAddress, StandardModel.Color))
           .Add(new(weak, NodeKind.GaugeFactor, StandardModel.Weak.TranscendentalAddress, StandardModel.Weak))
           .Add(new(hyper, NodeKind.GaugeFactor, StandardModel.Hypercharge.TranscendentalAddress, StandardModel.Hypercharge))
           .Add(new(product, NodeKind.GaugeProduct, X.PiMod(X.Pi),
               "SU(3)_C x SU(2)_L x U(1)_Y"));

        // Three independent gauge factors converge on one shared product node.
        dag.Link(phase, color, EdgeKind.Projection, StandardModel.Color.TranscendentalAddress)
           .Link(phase, weak, EdgeKind.Projection, StandardModel.Weak.TranscendentalAddress)
           .Link(phase, hyper, EdgeKind.Projection, StandardModel.Hypercharge.TranscendentalAddress)
           .Link(color, product, EdgeKind.FactorOf)
           .Link(weak, product, EdgeKind.FactorOf)
           .Link(hyper, product, EdgeKind.FactorOf);
    }

    private static void AddMatter(QisitDag dag)
    {
        foreach (var rep in StandardModel.Matter)
        {
            NodeId id = new($"sm/matter/{rep.Name}");
            dag.Add(new(id, rep.Name == "Phi" ? NodeKind.Higgs : NodeKind.MatterRepresentation, Payload: rep));

            dag.Link(new("sm/gauge/color"), id, EdgeKind.ActsOn, label: rep.ColorRepresentation)
               .Link(new("sm/gauge/weak"), id, EdgeKind.ActsOn, label: rep.WeakRepresentation)
               .Link(new("sm/gauge/hypercharge"), id, EdgeKind.ActsOn, label: rep.HyperchargeSymbol);
        }
    }

    private static void AddElectroweak(QisitDag dag)
    {
        NodeId ew = new("sm/electroweak");
        NodeId em = new("sm/electromagnetic");

        dag.Add(new(ew, NodeKind.Electroweak, Payload: "SU(2)_L x U(1)_Y"))
           .Add(new(em, NodeKind.Electromagnetic, Payload: "U(1)_EM"));

        dag.Link(new("sm/gauge/weak"), ew, EdgeKind.FactorOf)
           .Link(new("sm/gauge/hypercharge"), ew, EdgeKind.FactorOf)
           .Link(new("sm/matter/Phi"), ew, EdgeKind.CoupledBy, label: "Higgs field")
           .Link(ew, em, EdgeKind.BreaksTo, label: "Q_EM = T_3 + Y");
    }
}

public static class Program
{
    public static void Main()
    {
        // The branch ancestry was checked before this model is built.
        // QisitDag.Link also rejects every edge that would introduce a cycle.
        QisitDag dag = QisitStandardModelDag.Build(
            branch: "main",
            host: "qisit.net",
            resource: "/HTTP/fasta");

        Console.WriteLine($"DAG nodes={dag.Nodes.Count} edges={dag.Edges.Count}");

        foreach (DagNode node in dag.Nodes)
        {
            string coordinate = node.Coordinate is null ? "" : $" @ {ExprFormat.Format(node.Coordinate)}";
            Console.WriteLine($"{node.Id} :: {node.Kind}{coordinate}");
        }

        Console.WriteLine("collapse=false");
    }
}
