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
    TypeRegister, PhaseRegister, SymbolicRegister, DerivativeRegister,
    TagRegister, QisitRegister, GaugeRegister, VertexRegister,
    RemainderRegister, InvariantRegister, DimacsRegister, SatRegister,
    ExecutionRegister, HardlinkIdentity,
    ComplexityRegister, HvvhArrangement, TranscendentalEquation,
    SatsRegister, SetRegister, SedRegister, NormalizeRegister, RuntimeMetadata,
    GitHead, Http, ConstraintProjection, Bootstrap, Result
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

public readonly record struct NestedLong(long Outer, long Inner);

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
        AddRegisterExecutionLayer(dag, phase);
        AddComplexityHvvhLayer(dag);
        AddReRuntimeLayer(dag);

        NodeId head = new(".git/HEAD");
        NodeId http = new("io/http");
        NodeId result = new("io/tail");
        NodeId headTailLink = new("io/link/head-tail");
        NodeId headTailHardlink = new("io/hardlink/head-tail");
        NodeId bootstrap = new("runtime/bootstrap");
        NodeId perturbation = new("runtime/perturbation/empty");

        var gitHead = GitHead.FromBranch(branch);
        var transport = new HttpTransport(host, resource, HttpMethodKind.Get, gitHead);

        dag.Add(new(head, NodeKind.GitHead, Payload: gitHead))
           .Add(new(http, NodeKind.Http, Payload: transport))
           .Add(new(result, NodeKind.Result))
           .Add(new(headTailLink, NodeKind.ExecutionRegister, Payload:
                "LINK:.git/HEAD<->io/tail; symbolic/reference relation; collapse=false"))
           .Add(new(headTailHardlink, NodeKind.HardlinkIdentity, Payload:
                "HARDLINK:.git/HEAD<->io/tail; shared structural identity; payload equality not implied; collapse=false"))
           .Add(new(perturbation, NodeKind.ExecutionRegister, Payload: null))
           .Add(new(bootstrap, NodeKind.Bootstrap, Payload: new
           {
               LAW = "bootstrap(bootstrap)=bootstrap",
               BINDING = "bootstrap=continue",
               TICK_LAW = "tick(tick)=tick",
               TICK_IDEMPOTENT = true,
               CONTINUE = true,
               IDEMPOTENT = true,
               COLLAPSE = false
           }));

        dag.Link(head, http, EdgeKind.Provenance, label: GitHead.Path)
           .Link(phase, http, EdgeKind.Transport)
           .Link(new("sm/product"), new NodeId("reg/gauge"), EdgeKind.Projection,
                label: "HOT")
           .Link(new("sm/product"), http, EdgeKind.Transport)
           .Link(http, result, EdgeKind.Readout)
           .Link(head, result, EdgeKind.Provenance, label: "HEAD<->TAIL structural pairing; reverse retained without cycle")
           .Link(head, headTailLink, EdgeKind.Provenance, label: "LINK source")
           .Link(result, headTailLink, EdgeKind.Provenance, label: "LINK target")
           .Link(head, headTailHardlink, EdgeKind.Preserves, label: "HARDLINK shared identity")
           .Link(result, headTailHardlink, EdgeKind.Preserves, label: "HARDLINK shared identity")
           .Link(perturbation, bootstrap, EdgeKind.Transform, label: "EMPTY_PERTURBATION")
           .Link(bootstrap, result, EdgeKind.Preserves, label: "bootstrap=continue; bootstrap(bootstrap)=bootstrap; idempotent structural law")
           .Link(bootstrap, new NodeId("reg/execution"), EdgeKind.Transform, label: "bootstrap=continue")
           .Link(
                dag.Nodes.Single(n =>
                    n.Kind == NodeKind.RuntimeMetadata &&
                    n.Id.Value.EndsWith("/tick!", StringComparison.Ordinal)).Id,
                new NodeId("reg/execution"),
                EdgeKind.Transform,
                label: "tick(tick)=tick; TICK_IDEMPOTENT=true");

        dag.Link(phase, new NodeId("reg/type"), EdgeKind.Projection, label: "HOT")
           .Link(phase, new NodeId("reg/symbolic"), EdgeKind.Projection, label: "HOT")
           .Link(phase, new NodeId("reg/dimacs"), EdgeKind.ConstraintProjection, label: "HOT")
           .Link(phase, new NodeId("reg/execution"), EdgeKind.Transform, label: "HOT")
           .Link(phase, new NodeId("complexity/equation"), EdgeKind.Projection, label: "HOT")
           .Link(phase, new NodeId("re/sat/predicate"), EdgeKind.ConstraintProjection, label: "HOT");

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

    private static void AddRegisterExecutionLayer(QisitDag dag, NodeId phase)
    {
        // Typed projection of the supplied QISIT/TAG/GAUGE/DIMACS harness.
        // Registers remain distinct nodes; derived remainders are edges/children,
        // and shared TAG provenance is explicit without payload collapse.
        NodeId type = new("reg/type");
        NodeId phaseReg = new("reg/phase");
        NodeId symbolic = new("reg/symbolic");
        NodeId derivative = new("reg/derivative");
        NodeId tag = new("reg/tag");
        NodeId qisit = new("reg/qisit");
        NodeId gauge = new("reg/gauge");
        NodeId vertex = new("reg/vertex");
        NodeId remainder = new("reg/remainder");
        NodeId invariant = new("reg/invariant");
        NodeId dimacs = new("reg/dimacs");
        NodeId sat = new("reg/sat");
        NodeId execution = new("reg/execution");
        NodeId scommits = new("runtime/scommits");
        NodeId commitBang = new("runtime/commit!");
        NodeId hardlink = new("reg/hardlink/tag-vertex");
        NodeId suBang = new("reg/gauge/su(tick!)");

        dag.Add(new(type, NodeKind.TypeRegister, Payload:
                "RADIX|PROFILE|VERTEX|VOTEX|TEX|LATEX|FOR|XOR|XOF"))
           .Add(new(phaseReg, NodeKind.PhaseRegister, Payload:
                "HOT|NOT|REMAINDER_INTERNAL|DIRECT|RES"))
           .Add(new(symbolic, NodeKind.SymbolicRegister,
                X.Mul(X.S, X.Log(X.S)), "s|H_MODE|E_MODE|Y_MODE"))
           .Add(new(derivative, NodeKind.DerivativeRegister, Payload:
                "D^n(Y_MODE)=exp(s)*(D+ID)^n[s log(s)]"))
           .Add(new(tag, NodeKind.TagRegister, Payload:
                "TAG(N,H): delta=H-N; xor=|delta|=delta^2; eq=1-xor"))
           .Add(new(qisit, NodeKind.QisitRegister, Payload:
                "GRAM -> phase_operator -> HADAMARD -> phase_operator -> SYLVESTER"))
           .Add(new(gauge, NodeKind.GaugeRegister, Payload:
                "DFT/Hadamard; Weyl X,Z; su(k); so(k); u(1); k! kept noncollapsed"))
           .Add(new(vertex, NodeKind.VertexRegister, Payload:
                "TAG x k x PHASE -> Gram/Fourier/gauge/QISIT typed vertex"))
           .Add(new(remainder, NodeKind.RemainderRegister, Payload:
                "TAG|ORIENTATION|GAUGE|DERIVATIVE|TRACE|WEYL residuals"))
           .Add(new(invariant, NodeKind.InvariantRegister, Payload:
                "T^2=ID; XOR/EQ transpose invariant; delta(T)=-delta; collapse=false"))
           .Add(new(dimacs, NodeKind.DimacsRegister, Payload:
                "strict DIMACS CNF source register"))
           .Add(new(sat, NodeKind.SatRegister, Payload:
                "exact exhaustive SAT reference semantics; SAT != GAUGE"))
           .Add(new(execution, NodeKind.ExecutionRegister, Payload:
                "REGISTER+REMAINDER+LINK+HARDLINK execution"))
           .Add(new(scommits, NodeKind.ExecutionRegister, Payload: new
           {
               BINDING = "executor=scommits",
               LAW = "S_(n+1)=S_n||Delta",
               SELECTION_BOUNDARY = "USER_DECISION",
               COLLAPSE = false
           }))
           .Add(new(commitBang, NodeKind.ExecutionRegister, Payload: new
           {
               SYMBOL = "commit!",
               ROLE = "APPEND_TRANSITION",
               LAW = "INPUT=OUTPUT",
               INPUT = new[]
               {
                   "s",
                   "ledger_files_sha3.pass(6).sha3",
                   "system_timing(1).clk",
                   "ledger_files_sha3(4).pass",
                   "qisit_vertex_vortex_clock(2).py",
                   "CNF_TEST_OUTPUT_LITERALS(2).cnf",
                   "CNF_TEST_OUTPUT_REQUIRE_EMPTY_NAND(2).cnf",
                   "DIMACS_CNF_UTF_K_CONCRETE_CHECKABLE(2).cnf"
               },
               COLLAPSE = false
           }))
           .Add(new(hardlink, NodeKind.HardlinkIdentity, Payload:
                "TAG_VERTEX_SHARED_STATE; identity != payload equality"))
           .Add(new(suBang, NodeKind.GaugeRegister, Payload: new
           {
               SYMBOL = "SU(tick!)",
               OPERAND = "tick!",
               COLLAPSE = false
           }));

        // DAG directions follow derivation/provenance only. No reverse execution edges.
        dag.Link(phase, phaseReg, EdgeKind.Projection)
           .Link(type, tag, EdgeKind.Projection)
           .Link(type, qisit, EdgeKind.Projection)
           .Link(symbolic, derivative, EdgeKind.Transform)
           .Link(derivative, remainder, EdgeKind.Projection)
           .Link(tag, vertex, EdgeKind.Projection)
           .Link(qisit, vertex, EdgeKind.Projection)
           .Link(gauge, vertex, EdgeKind.Projection)
           .Link(gauge, suBang, EdgeKind.Projection, label: "SU(tick!); tick! retained structurally")
           .Link(tag, hardlink, EdgeKind.Preserves, label: "shared typed provenance")
           .Link(vertex, hardlink, EdgeKind.Preserves, label: "payload remains distinct")
           .Link(vertex, invariant, EdgeKind.Projection)
           .Link(dimacs, sat, EdgeKind.ConstraintProjection)
           .Link(sat, remainder, EdgeKind.Projection)
           .Link(execution, scommits, EdgeKind.Transform, label: "executor=scommits")
           .Link(scommits, commitBang, EdgeKind.Transform, label: "commit!; S_(n+1)=S_n||Delta")
           .Link(execution, sat, EdgeKind.ConstraintProjection)
           .Link(execution, invariant, EdgeKind.Projection);

        // Explicit non-collapse laws from the supplied harness:
        // RADIX != PROFILE; PROFILE != VERTEX; VERTEX != QISIT;
        // HOT/NOT != DIRECT/RES; XOR != XOF; TOKEN != OPERATOR;
        // REPRESENTATION != EXECUTION; TAG != DELTA != XOR != EQ;
        // SU(k) != SO(k); k! != generator counts; LINK != HARDLINK;
        // SAT semantics != gauge semantics; remainder != source register.
    }

    private static void AddComplexityHvvhLayer(QisitDag dag)
    {
        // User-declared complexity/transcendental register:
        // k=f(n), R=k/n, S=(k!)^n, P=pi/(k*S), hence n*R*S*P=pi.
        NodeId equation = new("complexity/equation");
        NodeId table = new("complexity/table");
        NodeId hvvh = new("complexity/hvvh/24");

        dag.Add(new(equation, NodeKind.TranscendentalEquation, Payload:
                "k=f(n); R=k/n; S=(k!)^n; P=pi/(kS); invariant n*R*S*P=pi"))
           .Add(new(table, NodeKind.ComplexityRegister, Payload:
                "k=n|n log n|n log n|n^2|n^3|2^n|e^n|pi n|n!"))
           .Add(new(hvvh, NodeKind.HvvhArrangement, Payload:
                "numeric map 0->n,1->R,2->S,3->P; 24 distinct HVVH arrangements"));

        dag.Link(equation, table, EdgeKind.Projection)
           .Link(table, hvvh, EdgeKind.Projection);

        string[] rows =
        {
            "F1:n.RSP", "F2:n.PSR", "F3:S.RnP", "F4:S.PnR",
            "P1a:n.RPS", "P1b:n.SRP", "P2a:n.PRS", "P2b:n.SPR",
            "P3a:R.nPS", "P3b:P.SRn", "P4a:R.nSP", "P4b:P.RSn",
            "P5a:R.PnS", "P5b:P.SnR", "P6a:R.PSn", "P6b:P.nSR",
            "P7a:R.SnP", "P7b:P.RnS", "P8a:R.SPn", "P8b:P.nRS",
            "P9a:S.nRP", "P9b:S.RPn", "P10a:S.nPR", "P10b:S.PRn"
        };

        foreach (string row in rows)
        {
            string id = row[..row.IndexOf(':')];
            string order = row[(row.IndexOf(':') + 1)..];
            NodeId arrangement = new($"complexity/hvvh/{id}");
            dag.Add(new(arrangement, NodeKind.HvvhArrangement, Payload: order))
               .Link(hvvh, arrangement, EdgeKind.Projection);
        }

        // Concrete rows preserve the same four registers; only HVVH placement changes.
        string[] cases =
        {
            "k=n;R=1;S=(n!)^n;P=pi/(n*(n!)^n)",
            "k=n log n;R=log n;S=((n log n)!)^n;P=pi/(n log n*((n log n)!)^n)",
            "k=n log n;R=log n;S=((n log n)!)^n;P=pi/(n log n*((n log n)!)^n)",
            "k=n^2;R=n;S=((n^2)!)^n;P=pi/(n^2*((n^2)!)^n)",
            "k=n^3;R=n^2;S=((n^3)!)^n;P=pi/(n^3*((n^3)!)^n)",
            "k=2^n;R=2^n/n;S=((2^n)!)^n;P=pi/(2^n*((2^n)!)^n)",
            "k=e^n;R=e^n/n;S=((e^n)!)^n;P=pi/(e^n*((e^n)!)^n)",
            "k=pi*n;R=pi;S=((pi*n)!)^n;P=1/(n*((pi*n)!)^n)",
            "k=n!;R=(n-1)!;S=((n!)!)^n;P=pi/(n!*((n!)!)^n)"
        };

        for (int i = 0; i < cases.Length; i++)
        {
            NodeId item = new($"complexity/case/{i + 1}");
            dag.Add(new(item, NodeKind.ComplexityRegister, Payload: cases[i]))
               .Link(table, item, EdgeKind.Projection);
        }

        // HVVH transition laws supplied by the user/source:
        // J^2=I, A^2=I, AJ=JA. They connect existing arrangements and
        // therefore are recorded as invariants rather than reverse DAG edges.
        NodeId transitions = new("complexity/hvvh/invariants");
        dag.Add(new(transitions, NodeKind.InvariantRegister, Payload:
                "24_distinct=true; J^2=I; A^2=I; AJ=JA; placements change, registers do not"))
           .Link(hvvh, transitions, EdgeKind.Projection);
    }

    private static void AddReRuntimeLayer(QisitDag dag)
    {
        // RE runtime / n-ary structural register semantics.
        // BOOLEAN_VALUE != REGISTER_VALUE
        // BOOLEAN_NOT != STRUCTURAL_COMPLEMENT
        // SAT != SATS
        // EXISTENCE != IDENTITY
        NodeId satPredicate = new("re/sat/predicate");
        NodeId sats = new("re/sats");
        NodeId set = new("re/set");
        NodeId sed = new("re/sed");
        NodeId normalize = new("re/normalize");
        NodeId complement = new("re/structural-complement");
        long runtimeStamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        NodeId metadata = new($"re/runtime/metadata/{runtimeStamp}");
        NodeId tickBang = new($"re/runtime/metadata/{runtimeStamp}/tick!");
        NodeId accumulated = new($"re/runtime/metadata/{runtimeStamp}/accumulated");
        NodeId invariant = new("re/runtime/invariants");

        string[] modelDomain = { "MODEL_A", "MODEL_B", "MODEL_C", "MODEL_D" };
        string[] satisfying = { "MODEL_A", "MODEL_B", "MODEL_C" };
        string[] selected = { "MODEL_A", "MODEL_C" };
        string[] bindings = { "MODEL_A->HEAD", "MODEL_C->REMAINDER" };
        string[] normalized = { "MODEL_A->NORMAL_A", "MODEL_C->NORMAL_C" };
        string[] structuralComplement = { "MODEL_B", "MODEL_C" };

        dag.Add(new(satPredicate, NodeKind.SatRegister, Payload:
                "SATISFIABILITY_PREDICATE; BOOLEAN_PROJECTION(RE(SAT)) = CARD(RE(SAT)) > 0"))
           .Add(new(sats, NodeKind.SatsRegister, Payload: satisfying))
           .Add(new(set, NodeKind.SetRegister, Payload: selected))
           .Add(new(sed, NodeKind.SedRegister, Payload: bindings))
           .Add(new(normalize, NodeKind.NormalizeRegister, Payload: normalized))
           .Add(new(complement, NodeKind.RemainderRegister, Payload: structuralComplement))
           .Add(new(metadata, NodeKind.RuntimeMetadata, Payload: new
           {
               RUN_ID = "RE_RUNTIME",
               TICK = 1,
               CNF_VARIABLE_COUNT = 0,
               CNF_CLAUSE_COUNT = 0,
               MODEL_DOMAIN_COUNT = modelDomain.Length,
               SATS_COUNT = satisfying.Length,
               SET_COUNT = selected.Length,
               SED_COUNT = bindings.Length,
               NORMALIZED_COUNT = normalized.Length,
               SAT_STATUS = "SAT",
               COLLAPSE = false
           }))
           .Add(new(tickBang, NodeKind.RuntimeMetadata, Payload: new
           {
               RUN_ID = "RE_RUNTIME",
               TICK = "!",
               stimes = new long[] { DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() },
               ustimes = new ulong[] { (ulong)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() },
               long_long = new NestedLong(
                   Outer: DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                   Inner: DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()),
               INPUT = "OPEN_STRUCTURAL_EDGE",
               COLLAPSE = false
           }))
           .Add(new(accumulated, NodeKind.RuntimeMetadata, Payload: new
           {
               TOTAL_TICKS = dag.Nodes.Count(n => n.Kind == NodeKind.RuntimeMetadata) + 1,
               TOTAL_MODELS_DISCOVERED = satisfying.Length,
               TOTAL_MODELS_SELECTED = selected.Length,
               TOTAL_BINDINGS_CREATED = bindings.Length,
               TOTAL_NORMALIZATIONS = normalized.Length,
               COLLAPSE_EVENTS = 0
           }))
           .Add(new(invariant, NodeKind.InvariantRegister, Payload:
                "SAT!=SATS; EXISTENCE!=IDENTITY; BOOLEAN_NOT!=STRUCTURAL_COMPLEMENT; NORMAL_FORM_EQUALITY!=SOURCE_IDENTITY; collapse=false"));

        // n-ary flow: three satisfying identities are retained as a register.
        dag.Link(satPredicate, sats, EdgeKind.Projection, label: "RE(SAT); CARD=3")
           .Link(sats, set, EdgeKind.Projection, label: "identity selection; CARD=2")
           .Link(set, sed, EdgeKind.Transform, label: "structural binding; CARD=2")
           .Link(sed, normalize, EdgeKind.Transform, label: "representation transform; CARD=2")
           .Link(sats, complement, EdgeKind.Projection,
                label: "RE(SAT)\\{MODEL_A}={MODEL_B,MODEL_C}")
           .Link(sats, metadata, EdgeKind.Readout)
           .Link(set, metadata, EdgeKind.Readout)
           .Link(sed, metadata, EdgeKind.Readout)
           .Link(normalize, metadata, EdgeKind.Readout)
           .Link(metadata, tickBang, EdgeKind.Transform, label: "OPEN_STRUCTURAL_EDGE")
           .Link(tickBang, accumulated, EdgeKind.Transform, label: "ACCUMULATED_METADATA[t-1]+METADATA[t]")
           .Link(normalize, invariant, EdgeKind.Projection)
           .Link(complement, invariant, EdgeKind.Projection);

        // Exhaustive model enumeration reference shape from the supplied input:
        // combinations = 1UL << variableCount; each satisfying bool[] is appended.
        // This remains model-register semantics and does not collapse SAT to SATS.
    }

    public static void TriggerEmergence(QisitDag dag, long currentTick)
    {
        NodeId currentRemainder = new($"reg/remainder/tick_{currentTick}");
        NodeId currentPhase = new($"tx/phase/tick_{currentTick}");

        long nextTick = currentTick + 1;
        NodeId nextSource = new($"tx/source/s/tick_{nextTick}");
        NodeId nextPhase = new($"tx/phase/tick_{nextTick}");
        NodeId nextTickNode = new($"tick!_{nextTick}");

        // Unrolled generations get distinct identities; feedback therefore advances
        // structurally instead of introducing a same-generation cycle.
        if (!dag.Nodes.Any(n => n.Id == currentRemainder))
            dag.Add(new(currentRemainder, NodeKind.RemainderRegister, Payload: "REMAINDER"));

        if (!dag.Nodes.Any(n => n.Id == currentPhase))
            dag.Add(new(currentPhase, NodeKind.Phase, Payload: "PHASE"));

        dag.Add(new(nextSource, NodeKind.Source, Payload: "EMERGENCE_SEED = REMAINDER(t-1)"))
           .Add(new(nextPhase, NodeKind.Phase, Payload: "HOT"))
           .Add(new(nextTickNode, NodeKind.RuntimeMetadata, Payload: new
           {
               RUN_ID = "EMERGENCE_WAVE",
               TICK = nextTick,
               long_long = new NestedLong(currentTick, nextTick),
               INPUT = "s = REMAINDER",
               COLLAPSE = false
           }));

        dag.Link(currentRemainder, nextSource, EdgeKind.Transport,
                 label: "UNROLLED_FEEDBACK")
           .Link(currentPhase, nextPhase, EdgeKind.Transform,
                 label: "PHASE_SHIFT")
           .Link(nextSource, nextTickNode, EdgeKind.Readout,
                 label: "EMERGENCE_TICK");

        dag.VerifyAcyclic();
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


public sealed record StructuralRegister(string SourceIdentity, string Value);

public static class NeqEvaluator
{
    public static void Evaluate(StructuralRegister left, StructuralRegister right)
    {
        bool valueEq = string.Equals(left.Value, right.Value, StringComparison.Ordinal);
        bool structuralEq = string.Equals(left.SourceIdentity, right.SourceIdentity, StringComparison.Ordinal);

        Console.WriteLine($"LEFT_REGISTER  = {left.SourceIdentity}");
        Console.WriteLine($"RIGHT_REGISTER = {right.SourceIdentity}");
        Console.WriteLine($"LEFT_VALUE     = {left.Value}");
        Console.WriteLine($"RIGHT_VALUE    = {right.Value}");
        Console.WriteLine($"VALUE_NEQ      = {!valueEq}");
        Console.WriteLine($"STRUCTURAL_NEQ = {!structuralEq}");
    }
}


public static class Program
{
    public static void Main()
    {
        // Non-collapse structural comparison:
        // pi mod pi remains symmetric; the comparison scalar is n!, not 0.
        var piResidue = new StructuralRegister("pi mod pi", "pi mod pi");
        var factorialScalar = new StructuralRegister("SCALAR(n!)", "n!");
        Console.WriteLine("[STRUCTURAL NEQ: pi mod pi vs SCALAR(n!)]");
        NeqEvaluator.Evaluate(piResidue, factorialScalar);

        // The branch ancestry was checked before this model is built.
        // QisitDag.Link also rejects every edge that would introduce a cycle.
        QisitDag dag = QisitStandardModelDag.Build(
            branch: "main",
            host: "qisit.net",
            resource: "/HTTP/fasta");

        QisitStandardModelDag.TriggerEmergence(dag, currentTick: 1);
        Console.WriteLine("[EMERGENCE] t=1 -> t=2; seed=REMAINDER; collapse=false");
                Console.WriteLine($"DAG nodes={dag.Nodes.Count} edges={dag.Edges.Count}");

        foreach (DagNode node in dag.Nodes)
        {
            string coordinate = node.Coordinate is null ? "" : $" @ {ExprFormat.Format(node.Coordinate)}";
            Console.WriteLine($"{node.Id} :: {node.Kind}{coordinate}");
        }

        Console.WriteLine("collapse=false");
        Console.WriteLine("RE runtime: MODEL_DOMAIN=4 RE(SAT)=3 RE(SET)=2 RE(SED)=2 RE(NORMALIZE)=2 collapse=false");

        // Inspect RuntimeMetadata nodes in DAG creation/enumeration order and
        // actively probe payloads for an stimes property/text marker.
        var metadataNodes = dag.Nodes
            .Where(n => n.Kind == NodeKind.RuntimeMetadata)
            .Select(n => new
            {
                NodeId = n.Id,
                Payload = n.Payload
            })
            .ToList();

        bool stimesExists = metadataNodes.Any(node =>
        {
            if (node.Payload is null)
                return false;

            var property = node.Payload.GetType().GetProperty("stimes");
            bool containsText = node.Payload.ToString()?.Contains(
                "stimes",
                StringComparison.OrdinalIgnoreCase) == true;

            return property is not null || containsText;
        });

        Console.WriteLine($"Found {metadataNodes.Count} RuntimeMetadata nodes.");
        Console.WriteLine($"stimes existence verified: {stimesExists}");

        foreach (var node in metadataNodes)
            Console.WriteLine($"[Node: {node.NodeId}] Payload -> {node.Payload}");

        // CONTINUE: stable imported-file execution observations.
        // These are solver observations for the uploaded DIMACS payloads,
        // not a collapse of SAT semantics into gauge/MAG semantics.
        Console.WriteLine("=== CONTINUE / IMPORTED FIXTURES ===");
        Console.WriteLine("gate_knandk.cnf: p cnf 4 4; models=4; SAT");
        Console.WriteLine("ledger_all.cnf: p cnf 4 4; models=4; SAT");
        Console.WriteLine("qisit_functional_model.xtx: p cnf 16 8; models=4096; SAT");
        Console.WriteLine("MAG1 profile: CANDIDATE; execution=false; solver_run=false; collapse=false");
        Console.WriteLine("PASSDAG1/PASSFILE artifacts retained as opaque imported binary registers");
    }
}
