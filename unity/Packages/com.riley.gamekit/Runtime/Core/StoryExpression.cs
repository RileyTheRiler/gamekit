using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GameKit.Core
{
    /// <summary>
    /// Compiles and evaluates GameKit story expressions (matching Godot Expression syntax).
    /// </summary>
    public sealed class StoryExpression
    {
        public interface IEvalContext
        {
            bool TryGetVariable(string name, out object value);
            bool TryCallMethod(string name, object[] args, out object result, out string error);
            bool IsTruthy(object value);
        }

        private readonly Node _root;

        private StoryExpression(Node root)
        {
            _root = root;
        }

        public static bool TryParse(string source, out StoryExpression expression, out string error)
        {
            expression = null;
            error = null;
            if (string.IsNullOrWhiteSpace(source))
            {
                error = "empty expression";
                return false;
            }
            try
            {
                var tokens = Tokenize(source);
                var parser = new Parser(tokens);
                var root = parser.ParseExpression();
                if (!parser.IsAtEnd)
                    throw new ParseException("unexpected token '" + parser.Current.Text + "'");
                expression = new StoryExpression(root);
                return true;
            }
            catch (ParseException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public bool TryEvaluate(IEvalContext ctx, out object result, out string error)
        {
            result = null;
            error = null;
            try
            {
                result = Eval(_root, ctx);
                return true;
            }
            catch (EvalException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static object Eval(Node node, IEvalContext ctx)
        {
            var lit = node as LiteralNode;
            if (lit != null) return lit.Value;

            var id = node as IdentNode;
            if (id != null)
            {
                object val;
                if (ctx.TryGetVariable(id.Name, out val))
                    return val;
                throw new EvalException("unknown identifier '" + id.Name + "'");
            }

            var arr = node as ArrayNode;
            if (arr != null)
            {
                var list = new List<object>(arr.Items.Count);
                for (int i = 0; i < arr.Items.Count; i++)
                    list.Add(Eval(arr.Items[i], ctx));
                return list;
            }

            var dict = node as DictNode;
            if (dict != null)
            {
                var map = new Dictionary<string, object>(dict.Entries.Count);
                for (int i = 0; i < dict.Entries.Count; i++)
                {
                    var keyObj = Eval(dict.Entries[i].Key, ctx);
                    map[StoryJson.FormatValue(keyObj)] = Eval(dict.Entries[i].Value, ctx);
                }
                return map;
            }

            var un = node as UnaryNode;
            if (un != null)
            {
                var v = Eval(un.Operand, ctx);
                if (un.Op == "not" || un.Op == "!") return !ctx.IsTruthy(v);
                if (un.Op == "-")
                {
                    if (v is long) return -(long)v;
                    return -StoryJson.AsDouble(v);
                }
                if (un.Op == "+")
                {
                    if (v is long) return (long)v;
                    return StoryJson.AsDouble(v);
                }
                throw new EvalException("unknown unary operator '" + un.Op + "'");
            }

            var bin = node as BinaryNode;
            if (bin != null)
            {
                if (bin.Op == "and" || bin.Op == "&&")
                    return ctx.IsTruthy(Eval(bin.Left, ctx)) && ctx.IsTruthy(Eval(bin.Right, ctx));
                if (bin.Op == "or" || bin.Op == "||")
                    return ctx.IsTruthy(Eval(bin.Left, ctx)) || ctx.IsTruthy(Eval(bin.Right, ctx));

                var left = Eval(bin.Left, ctx);
                var right = Eval(bin.Right, ctx);
                return EvalBinary(bin.Op, left, right);
            }

            var tern = node as TernaryNode;
            if (tern != null)
            {
                return ctx.IsTruthy(Eval(tern.Condition, ctx))
                    ? Eval(tern.WhenTrue, ctx)
                    : Eval(tern.WhenFalse, ctx);
            }

            var call = node as CallNode;
            if (call != null)
            {
                var args = new object[call.Args.Count];
                for (int i = 0; i < call.Args.Count; i++)
                    args[i] = Eval(call.Args[i], ctx);
                object res;
                string err;
                if (!ctx.TryCallMethod(call.Name, args, out res, out err))
                    throw new EvalException(err ?? ("unknown function '" + call.Name + "'"));
                return res;
            }

            var mem = node as MemberNode;
            if (mem != null)
            {
                var target = Eval(mem.Target, ctx);
                return EvalMember(target, mem.Member);
            }

            var mcall = node as MethodCallNode;
            if (mcall != null)
            {
                var target = Eval(mcall.Target, ctx);
                var args = new object[mcall.Args.Count];
                for (int i = 0; i < mcall.Args.Count; i++)
                    args[i] = Eval(mcall.Args[i], ctx);
                return EvalMemberCall(target, mcall.Method, args);
            }

            var idx = node as IndexNode;
            if (idx != null)
            {
                var target = Eval(idx.Target, ctx);
                var key = Eval(idx.Key, ctx);
                return EvalIndex(target, key);
            }

            throw new EvalException("unsupported expression node");
        }

        private static object EvalBinary(string op, object left, object right)
        {
            switch (op)
            {
                case "==": return StoryJson.DeepEquals(left, right);
                case "!=": return !StoryJson.DeepEquals(left, right);
                case "<": return CompareValues(left, right) < 0;
                case "<=": return CompareValues(left, right) <= 0;
                case ">": return CompareValues(left, right) > 0;
                case ">=": return CompareValues(left, right) >= 0;
                case "in": return ContainsValue(right, left);
                case "not in": return !ContainsValue(right, left);
                case "+":
                    if (left is string || right is string)
                        return StoryJson.FormatValue(left) + StoryJson.FormatValue(right);
                    var la = left as List<object>;
                    var lb = right as List<object>;
                    if (la != null && lb != null)
                    {
                        var combined = new List<object>(la.Count + lb.Count);
                        combined.AddRange(la);
                        combined.AddRange(lb);
                        return combined;
                    }
                    if (left is long && right is long) return (long)left + (long)right;
                    return StoryJson.AsDouble(left) + StoryJson.AsDouble(right);
                case "-":
                    if (left is long && right is long) return (long)left - (long)right;
                    return StoryJson.AsDouble(left) - StoryJson.AsDouble(right);
                case "*":
                    if (left is long && right is long) return (long)left * (long)right;
                    return StoryJson.AsDouble(left) * StoryJson.AsDouble(right);
                case "/":
                    if (left is long && right is long)
                    {
                        long r3 = (long)right;
                        if (r3 == 0) throw new EvalException("division by zero");
                        return (long)left / r3;
                    }
                    double rd = StoryJson.AsDouble(right);
                    if (rd == 0.0) throw new EvalException("division by zero");
                    return StoryJson.AsDouble(left) / rd;
                case "%":
                    if (left is long && right is long)
                    {
                        long r4 = (long)right;
                        if (r4 == 0) throw new EvalException("modulo by zero");
                        return (long)left % r4;
                    }
                    double rm = StoryJson.AsDouble(right);
                    if (rm == 0.0) throw new EvalException("modulo by zero");
                    return StoryJson.AsDouble(left) % rm;
                default:
                    throw new EvalException("unknown operator '" + op + "'");
            }
        }

        private static int CompareValues(object left, object right)
        {
            if (StoryJson.IsNumber(left) && StoryJson.IsNumber(right))
                return StoryJson.AsDouble(left).CompareTo(StoryJson.AsDouble(right));
            var ls = left as string;
            var rs = right as string;
            if (ls != null && rs != null)
                return string.CompareOrdinal(ls, rs);
            throw new EvalException("cannot compare values of incompatible types");
        }

        private static bool ContainsValue(object container, object item)
        {
            var list = container as List<object>;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                    if (StoryJson.DeepEquals(list[i], item)) return true;
                return false;
            }
            var dict = container as Dictionary<string, object>;
            if (dict != null)
                return item != null && dict.ContainsKey(StoryJson.FormatValue(item));
            var s = container as string;
            var sub = item as string;
            if (s != null && sub != null)
                return s.Contains(sub);
            return false;
        }

        private static object EvalMember(object target, string member)
        {
            var dict = target as Dictionary<string, object>;
            if (dict != null)
            {
                object val;
                if (dict.TryGetValue(member, out val)) return val;
                throw new EvalException("dictionary has no key '" + member + "'");
            }
            throw new EvalException("cannot access member '" + member + "'");
        }

        private static object EvalMemberCall(object target, string method, object[] args)
        {
            var list = target as List<object>;
            if (list != null)
            {
                switch (method)
                {
                    case "size": return (long)list.Count;
                    case "is_empty": return list.Count == 0;
                    case "has": return args.Length > 0 && ContainsValue(list, args[0]);
                    case "front": return list.Count > 0 ? list[0] : null;
                    case "back": return list.Count > 0 ? list[list.Count - 1] : null;
                }
            }
            var dict = target as Dictionary<string, object>;
            if (dict != null)
            {
                switch (method)
                {
                    case "size": return (long)dict.Count;
                    case "is_empty": return dict.Count == 0;
                    case "has": return args.Length > 0 && dict.ContainsKey(StoryJson.FormatValue(args[0]));
                    case "get":
                        if (args.Length == 0) return null;
                        object val;
                        if (dict.TryGetValue(StoryJson.FormatValue(args[0]), out val)) return val;
                        return args.Length > 1 ? args[1] : null;
                    case "keys":
                        var keys = new List<object>(dict.Count);
                        foreach (var k in dict.Keys) keys.Add(k);
                        return keys;
                    case "values":
                        var vals = new List<object>(dict.Count);
                        foreach (var v in dict.Values) vals.Add(v);
                        return vals;
                }
            }
            var s = target as string;
            if (s != null)
            {
                switch (method)
                {
                    case "length":
                    case "size": return (long)s.Length;
                    case "is_empty": return s.Length == 0;
                    case "contains": return args.Length > 0 && s.Contains(StoryJson.FormatValue(args[0]));
                    case "begins_with": return args.Length > 0 && s.StartsWith(StoryJson.FormatValue(args[0]), StringComparison.Ordinal);
                    case "ends_with": return args.Length > 0 && s.EndsWith(StoryJson.FormatValue(args[0]), StringComparison.Ordinal);
                    case "to_lower": return s.ToLowerInvariant();
                    case "to_upper": return s.ToUpperInvariant();
                    case "replace":
                        return args.Length >= 2
                            ? s.Replace(StoryJson.FormatValue(args[0]), StoryJson.FormatValue(args[1]))
                            : s;
                    case "strip_edges": return s.Trim();
                    case "substr":
                    {
                        if (args.Length == 0) return s;
                        int start = Math.Max(0, (int)StoryJson.AsLong(args[0]));
                        if (start >= s.Length) return "";
                        if (args.Length == 1) return s.Substring(start);
                        int len = Math.Max(0, Math.Min(s.Length - start, (int)StoryJson.AsLong(args[1])));
                        return s.Substring(start, len);
                    }
                }
            }
            throw new EvalException("unknown method '" + method + "'");
        }

        private static object EvalIndex(object target, object key)
        {
            var list = target as List<object>;
            if (list != null)
            {
                int idx = (int)StoryJson.AsLong(key);
                if (idx < 0) idx += list.Count;
                if (idx < 0 || idx >= list.Count)
                    throw new EvalException("array index out of range: " + idx);
                return list[idx];
            }
            var dict = target as Dictionary<string, object>;
            if (dict != null)
            {
                string k = StoryJson.FormatValue(key);
                object val;
                if (dict.TryGetValue(k, out val)) return val;
                throw new EvalException("missing dictionary key '" + k + "'");
            }
            throw new EvalException("cannot index target");
        }

        private abstract class Node { }

        private sealed class LiteralNode : Node
        {
            public readonly object Value;
            public LiteralNode(object value) { Value = value; }
        }

        private sealed class IdentNode : Node
        {
            public readonly string Name;
            public IdentNode(string name) { Name = name; }
        }

        private sealed class ArrayNode : Node
        {
            public readonly List<Node> Items;
            public ArrayNode(List<Node> items) { Items = items; }
        }

        private sealed class DictNode : Node
        {
            public readonly List<KeyValuePair<Node, Node>> Entries;
            public DictNode(List<KeyValuePair<Node, Node>> entries) { Entries = entries; }
        }

        private sealed class UnaryNode : Node
        {
            public readonly string Op;
            public readonly Node Operand;
            public UnaryNode(string op, Node operand) { Op = op; Operand = operand; }
        }

        private sealed class BinaryNode : Node
        {
            public readonly string Op;
            public readonly Node Left;
            public readonly Node Right;
            public BinaryNode(string op, Node left, Node right) { Op = op; Left = left; Right = right; }
        }

        private sealed class TernaryNode : Node
        {
            public readonly Node Condition;
            public readonly Node WhenTrue;
            public readonly Node WhenFalse;
            public TernaryNode(Node condition, Node whenTrue, Node whenFalse)
            {
                Condition = condition;
                WhenTrue = whenTrue;
                WhenFalse = whenFalse;
            }
        }

        private sealed class CallNode : Node
        {
            public readonly string Name;
            public readonly List<Node> Args;
            public CallNode(string name, List<Node> args) { Name = name; Args = args; }
        }

        private sealed class MemberNode : Node
        {
            public readonly Node Target;
            public readonly string Member;
            public MemberNode(Node target, string member) { Target = target; Member = member; }
        }

        private sealed class MethodCallNode : Node
        {
            public readonly Node Target;
            public readonly string Method;
            public readonly List<Node> Args;
            public MethodCallNode(Node target, string method, List<Node> args) { Target = target; Method = method; Args = args; }
        }

        private sealed class IndexNode : Node
        {
            public readonly Node Target;
            public readonly Node Key;
            public IndexNode(Node target, Node key) { Target = target; Key = key; }
        }

        private enum TokKind { Eof, Ident, Int, Float, String, Punct }

        private struct Token
        {
            public TokKind Kind;
            public string Text;
        }

        private static List<Token> Tokenize(string src)
        {
            var tokens = new List<Token>();
            int i = 0;
            while (i < src.Length)
            {
                char c = src[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }

                if (c == '\'' || c == '"')
                {
                    char quote = c;
                    i++;
                    var sb = new StringBuilder();
                    bool closed = false;
                    while (i < src.Length)
                    {
                        char ch = src[i++];
                        if (ch == quote) { closed = true; break; }
                        if (ch == '\\')
                        {
                            if (i >= src.Length) throw new ParseException("unterminated string escape");
                            char esc = src[i++];
                            switch (esc)
                            {
                                case 'n': sb.Append('\n'); break;
                                case 'r': sb.Append('\r'); break;
                                case 't': sb.Append('\t'); break;
                                case '\\': sb.Append('\\'); break;
                                case '\'': sb.Append('\''); break;
                                case '"': sb.Append('"'); break;
                                default: sb.Append(esc); break;
                            }
                        }
                        else sb.Append(ch);
                    }
                    if (!closed) throw new ParseException("unterminated string literal");
                    tokens.Add(new Token { Kind = TokKind.String, Text = sb.ToString() });
                    continue;
                }

                if (char.IsDigit(c))
                {
                    int start = i;
                    bool isFloat = false;
                    while (i < src.Length && char.IsDigit(src[i])) i++;
                    if (i + 1 < src.Length && src[i] == '.' && char.IsDigit(src[i + 1]))
                    {
                        isFloat = true;
                        i++;
                        while (i < src.Length && char.IsDigit(src[i])) i++;
                    }
                    tokens.Add(new Token { Kind = isFloat ? TokKind.Float : TokKind.Int, Text = src.Substring(start, i - start) });
                    continue;
                }

                if (char.IsLetter(c) || c == '_')
                {
                    int start = i;
                    while (i < src.Length && (char.IsLetterOrDigit(src[i]) || src[i] == '_')) i++;
                    tokens.Add(new Token { Kind = TokKind.Ident, Text = src.Substring(start, i - start) });
                    continue;
                }

                if (i + 1 < src.Length)
                {
                    string two = src.Substring(i, 2);
                    if (two == "==" || two == "!=" || two == "<=" || two == ">=" || two == "&&" || two == "||")
                    {
                        tokens.Add(new Token { Kind = TokKind.Punct, Text = two });
                        i += 2;
                        continue;
                    }
                }

                if ("()[]{},.:+-*/%<>!?".IndexOf(c) >= 0)
                {
                    tokens.Add(new Token { Kind = TokKind.Punct, Text = c.ToString() });
                    i++;
                    continue;
                }

                throw new ParseException("unexpected character '" + c + "'");
            }
            tokens.Add(new Token { Kind = TokKind.Eof, Text = "" });
            return tokens;
        }

        private sealed class Parser
        {
            private readonly List<Token> _tokens;
            private int _pos;

            public Parser(List<Token> tokens)
            {
                _tokens = tokens;
                _pos = 0;
            }

            public Token Current { get { return _tokens[_pos]; } }
            public bool IsAtEnd { get { return Current.Kind == TokKind.Eof; } }

            private Token Advance() { return _tokens[_pos++]; }

            private bool MatchPunct(string s)
            {
                if (Current.Kind == TokKind.Punct && Current.Text == s)
                {
                    _pos++;
                    return true;
                }
                return false;
            }

            private bool MatchKeyword(string s)
            {
                if (Current.Kind == TokKind.Ident && Current.Text == s)
                {
                    _pos++;
                    return true;
                }
                return false;
            }

            private void ExpectPunct(string s)
            {
                if (!MatchPunct(s))
                    throw new ParseException("expected '" + s + "', got '" + Current.Text + "'");
            }

            public Node ParseExpression() { return ParseTernary(); }

            private Node ParseTernary()
            {
                var expr = ParseOr();
                if (MatchKeyword("if"))
                {
                    var cond = ParseOr();
                    if (!MatchKeyword("else"))
                        throw new ParseException("expected 'else' in ternary expression");
                    var alt = ParseTernary();
                    return new TernaryNode(cond, expr, alt);
                }
                if (MatchPunct("?"))
                {
                    var whenTrue = ParseTernary();
                    ExpectPunct(":");
                    var whenFalse = ParseTernary();
                    return new TernaryNode(expr, whenTrue, whenFalse);
                }
                return expr;
            }

            private Node ParseOr()
            {
                var left = ParseAnd();
                while (MatchKeyword("or") || MatchPunct("||"))
                    left = new BinaryNode("or", left, ParseAnd());
                return left;
            }

            private Node ParseAnd()
            {
                var left = ParseNot();
                while (MatchKeyword("and") || MatchPunct("&&"))
                    left = new BinaryNode("and", left, ParseNot());
                return left;
            }

            private Node ParseNot()
            {
                if (MatchKeyword("not") || MatchPunct("!"))
                    return new UnaryNode("not", ParseNot());
                return ParseCompare();
            }

            private Node ParseCompare()
            {
                var left = ParseAdd();
                while (true)
                {
                    if (MatchPunct("==")) { left = new BinaryNode("==", left, ParseAdd()); continue; }
                    if (MatchPunct("!=")) { left = new BinaryNode("!=", left, ParseAdd()); continue; }
                    if (MatchPunct("<")) { left = new BinaryNode("<", left, ParseAdd()); continue; }
                    if (MatchPunct("<=")) { left = new BinaryNode("<=", left, ParseAdd()); continue; }
                    if (MatchPunct(">")) { left = new BinaryNode(">", left, ParseAdd()); continue; }
                    if (MatchPunct(">=")) { left = new BinaryNode(">=", left, ParseAdd()); continue; }
                    if (MatchKeyword("in")) { left = new BinaryNode("in", left, ParseAdd()); continue; }
                    if (Current.Kind == TokKind.Ident && Current.Text == "not" &&
                        _pos + 1 < _tokens.Count && _tokens[_pos + 1].Kind == TokKind.Ident && _tokens[_pos + 1].Text == "in")
                    {
                        _pos += 2;
                        left = new BinaryNode("not in", left, ParseAdd());
                        continue;
                    }
                    break;
                }
                return left;
            }

            private Node ParseAdd()
            {
                var left = ParseMul();
                while (true)
                {
                    if (MatchPunct("+")) { left = new BinaryNode("+", left, ParseMul()); continue; }
                    if (MatchPunct("-")) { left = new BinaryNode("-", left, ParseMul()); continue; }
                    break;
                }
                return left;
            }

            private Node ParseMul()
            {
                var left = ParseUnary();
                while (true)
                {
                    if (MatchPunct("*")) { left = new BinaryNode("*", left, ParseUnary()); continue; }
                    if (MatchPunct("/")) { left = new BinaryNode("/", left, ParseUnary()); continue; }
                    if (MatchPunct("%")) { left = new BinaryNode("%", left, ParseUnary()); continue; }
                    break;
                }
                return left;
            }

            private Node ParseUnary()
            {
                if (MatchPunct("-")) return new UnaryNode("-", ParseUnary());
                if (MatchPunct("+")) return new UnaryNode("+", ParseUnary());
                return ParsePostfix();
            }

            private Node ParsePostfix()
            {
                var node = ParsePrimary();
                while (true)
                {
                    if (MatchPunct("."))
                    {
                        if (Current.Kind != TokKind.Ident)
                            throw new ParseException("expected member name after '.'");
                        string name = Advance().Text;
                        if (MatchPunct("("))
                        {
                            var args = ParseArgList(")");
                            node = new MethodCallNode(node, name, args);
                        }
                        else
                        {
                            node = new MemberNode(node, name);
                        }
                        continue;
                    }
                    if (MatchPunct("["))
                    {
                        var key = ParseExpression();
                        ExpectPunct("]");
                        node = new IndexNode(node, key);
                        continue;
                    }
                    break;
                }
                return node;
            }

            private Node ParsePrimary()
            {
                if (Current.Kind == TokKind.Int)
                {
                    string txt = Advance().Text;
                    return new LiteralNode(long.Parse(txt, CultureInfo.InvariantCulture));
                }
                if (Current.Kind == TokKind.Float)
                {
                    string txt = Advance().Text;
                    return new LiteralNode(double.Parse(txt, CultureInfo.InvariantCulture));
                }
                if (Current.Kind == TokKind.String)
                {
                    return new LiteralNode(Advance().Text);
                }
                if (Current.Kind == TokKind.Ident)
                {
                    string name = Advance().Text;
                    if (name == "true") return new LiteralNode(true);
                    if (name == "false") return new LiteralNode(false);
                    if (name == "null") return new LiteralNode(null);
                    if (MatchPunct("("))
                    {
                        var args = ParseArgList(")");
                        return new CallNode(name, args);
                    }
                    return new IdentNode(name);
                }
                if (MatchPunct("("))
                {
                    var inner = ParseExpression();
                    ExpectPunct(")");
                    return inner;
                }
                if (MatchPunct("["))
                {
                    var items = ParseArgList("]");
                    return new ArrayNode(items);
                }
                if (MatchPunct("{"))
                {
                    var entries = new List<KeyValuePair<Node, Node>>();
                    if (!MatchPunct("}"))
                    {
                        while (true)
                        {
                            var key = ParseExpression();
                            ExpectPunct(":");
                            var val = ParseExpression();
                            entries.Add(new KeyValuePair<Node, Node>(key, val));
                            if (MatchPunct("}")) break;
                            ExpectPunct(",");
                            if (MatchPunct("}")) break;
                        }
                    }
                    return new DictNode(entries);
                }
                throw new ParseException("unexpected token '" + Current.Text + "'");
            }

            private List<Node> ParseArgList(string closing)
            {
                var list = new List<Node>();
                if (MatchPunct(closing)) return list;
                while (true)
                {
                    list.Add(ParseExpression());
                    if (MatchPunct(closing)) return list;
                    ExpectPunct(",");
                    if (MatchPunct(closing)) return list;
                }
            }
        }

        private sealed class ParseException : Exception
        {
            public ParseException(string msg) : base(msg) { }
        }

        private sealed class EvalException : Exception
        {
            public EvalException(string msg) : base(msg) { }
        }
    }
}
