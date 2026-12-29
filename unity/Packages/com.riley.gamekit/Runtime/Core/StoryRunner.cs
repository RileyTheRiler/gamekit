using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace GameKit.Core
{
    /// <summary>
    /// Game-neutral story core: loads a JSON story file, evaluates expressions and templates,
    /// turns paragraph lists into text, runs effect lists, builds choices, tracks cast state,
    /// checks static references, and round-trips versioned saves.
    /// Plays a branching story kept in one JSON file (format in story/README.md).
    /// </summary>
    public class StoryRunner
    {
        public const int SaveFormat = 1;

        public string StoryName = "story";
        public int SaveVersion = 1;
        public Dictionary<string, object> Data = new Dictionary<string, object>();
        public Dictionary<string, object> Nodes = new Dictionary<string, object>();
        public List<string> Errors = new List<string>();
        public List<string> StateInputs = new List<string>();
        public Dictionary<string, object> State = new Dictionary<string, object>();

        private readonly Dictionary<string, StoryExpression> _exprs = new Dictionary<string, StoryExpression>();
        private readonly Dictionary<string, List<KeyValuePair<bool, string>>> _tpls = new Dictionary<string, List<KeyValuePair<bool, string>>>();

        private static readonly HashSet<string> CastKeys = new HashSet<string>
        {
            "knows", "feels", "memory", "owes", "state"
        };

        private static readonly HashSet<string> CastVerbs = new HashSet<string>
        {
            "learn", "forget", "feel", "remember", "owe", "settle", "set"
        };

        public bool LoadStory(string path)
        {
            if (!File.Exists(path))
            {
                Fail("could not read " + path);
                return false;
            }
            return LoadStoryText(File.ReadAllText(path, Encoding.UTF8), path);
        }

        public bool LoadStoryText(string jsonText, string sourceLabel = "story")
        {
            object parsed;
            string err;
            if (!StoryJson.TryParse(jsonText, out parsed, out err))
            {
                Fail("could not parse " + sourceLabel);
                return false;
            }
            var dict = parsed as Dictionary<string, object>;
            if (dict == null)
            {
                Fail("could not parse " + sourceLabel);
                return false;
            }
            Data = (Dictionary<string, object>)StoryJson.ToWholeNumbers(dict);
            object nodesObj;
            var nDict = Data.TryGetValue("nodes", out nodesObj) ? nodesObj as Dictionary<string, object> : null;
            Nodes = nDict ?? new Dictionary<string, object>();
            return true;
        }

        protected void Fail(string msg)
        {
            Errors.Add(msg);
        }

        public void LogLine(string line)
        {
            var transcript = GetList(State, "transcript");
            if (transcript == null)
            {
                transcript = new List<object>();
                State["transcript"] = transcript;
            }
            transcript.Add(line);
        }

        // Reactions wait in State, so a save between two views keeps them.
        private const string WaitingReactions = "waiting_reactions";

        private int WaitingCount()
        {
            var waiting = GetList(State, WaitingReactions);
            return waiting == null ? 0 : waiting.Count;
        }

        /// <summary>Queues a line the player should see in the next view, at a place in the queue.</summary>
        private void AddReaction(int at, string who, string ev, string line)
        {
            var waiting = GetList(State, WaitingReactions);
            if (waiting == null)
            {
                waiting = new List<object>();
                State[WaitingReactions] = waiting;
            }
            waiting.Insert(at, new Dictionary<string, object> { { "who", who }, { "event", ev }, { "line", line } });
        }

        /// <summary>Moves the waiting reactions into this view and makes it the current one.</summary>
        private void OpenView(Dictionary<string, object> v)
        {
            v["reactions"] = GetList(State, WaitingReactions) ?? new List<object>();
            State.Remove(WaitingReactions);
            State["view"] = v;
        }

        // ---------- Helpers callable from story expressions ----------

        public bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool) return (bool)v;
            if (v is long) return (long)v != 0;
            if (v is int) return (int)v != 0;
            if (v is double) return (double)v != 0.0;
            if (v is float) return (float)v != 0f;
            var s = v as string;
            if (s != null) return s.Length != 0;
            return true;
        }

        public bool Has(string k)
        {
            var flags = GetDict(State, "flags");
            object val;
            return flags != null && flags.TryGetValue(k, out val) && Truthy(val);
        }

        public bool HasFlag(string k)
        {
            var flags = GetDict(State, "flags");
            return flags != null && flags.ContainsKey(k);
        }

        public object Flag(string k)
        {
            var flags = GetDict(State, "flags");
            object val;
            return flags != null && flags.TryGetValue(k, out val) ? val : null;
        }

        public string Table(string name, object key)
        {
            Dictionary<string, object> t = null;
            var tables = GetDict(Data, "tables");
            object tObj;
            if (tables != null && tables.TryGetValue(name, out tObj))
                t = tObj as Dictionary<string, object>;
            if (t == null && Data.TryGetValue(name, out tObj))
                t = tObj as Dictionary<string, object>;

            if (t == null)
            {
                Fail("unknown table " + name);
                return "";
            }
            string k = StoryJson.FormatValue(key);
            object val;
            return t.TryGetValue(k, out val) && val != null ? StoryJson.FormatValue(val) : "";
        }

        public List<object> Keys(string name)
        {
            var d = GetDict(Data, name);
            var outList = new List<object>();
            if (d != null)
            {
                foreach (var k in d.Keys) outList.Add(k);
            }
            return outList;
        }

        public object Pick(object c, object a, object b) { return Truthy(c) ? a : b; }

        public string Join(List<object> arr, string sep)
        {
            if (arr == null || arr.Count == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < arr.Count; i++)
            {
                if (i > 0) sb.Append(sep);
                sb.Append(StoryJson.FormatValue(arr[i]));
            }
            return sb.ToString();
        }

        public List<object> Without(List<object> arr, object x)
        {
            var outList = new List<object>();
            if (arr == null) return outList;
            for (int i = 0; i < arr.Count; i++)
                if (!StoryJson.DeepEquals(arr[i], x)) outList.Add(arr[i]);
            return outList;
        }

        public List<object> WithoutAll(List<object> arr, List<object> other)
        {
            var outList = new List<object>();
            if (arr == null) return outList;
            for (int i = 0; i < arr.Count; i++)
            {
                bool found = false;
                if (other != null)
                {
                    for (int j = 0; j < other.Count; j++)
                        if (StoryJson.DeepEquals(arr[i], other[j])) { found = true; break; }
                }
                if (!found) outList.Add(arr[i]);
            }
            return outList;
        }

        public List<object> Compact(List<object> arr)
        {
            var outList = new List<object>();
            if (arr == null) return outList;
            for (int i = 0; i < arr.Count; i++)
                if (arr[i] != null) outList.Add(arr[i]);
            return outList;
        }

        public List<object> Concat(List<object> a, List<object> b)
        {
            var outList = new List<object>();
            if (a != null) outList.AddRange(a);
            if (b != null) outList.AddRange(b);
            return outList;
        }

        public object Macro(string name, object a = null, object b = null)
        {
            var macros = GetDict(Data, "macros");
            object def;
            if (macros == null || !macros.TryGetValue(name, out def) || def == null)
            {
                Fail("unknown macro " + name);
                return null;
            }
            var dict = def as Dictionary<string, object>;
            object exprObj;
            if (dict != null && dict.TryGetValue("expr", out exprObj))
            {
                var exprStr = exprObj as string;
                if (exprStr != null) return Ev(exprStr, null, a, b);
            }
            return Value(def);
        }

        // ---------- Evaluation ----------

        public object Ev(string src, object it = null, object a = null, object b = null)
        {
            StoryExpression expr;
            if (!_exprs.TryGetValue(src, out expr))
            {
                string parseErr;
                if (!StoryExpression.TryParse(src, out expr, out parseErr))
                {
                    Fail("parse error in '" + src + "': " + parseErr);
                    return null;
                }
                _exprs[src] = expr;
            }
            var ctx = new RunnerEvalContext(this, it, a, b);
            object res;
            string evalErr;
            if (!expr.TryEvaluate(ctx, out res, out evalErr))
            {
                object nodeId = null;
                State.TryGetValue("node", out nodeId);
                Fail("evaluation failed in '" + src + "' at node " + StoryJson.FormatValue(nodeId) + ": " + evalErr);
                return null;
            }
            return res;
        }

        protected virtual bool TryCallCustomMethod(string name, object[] args, out object result, out string error)
        {
            result = null;
            error = null;
            return false;
        }

        public object Value(object v, object it = null)
        {
            var dict = v as Dictionary<string, object>;
            if (dict != null)
            {
                object exprObj;
                if (dict.TryGetValue("expr", out exprObj) && exprObj is string)
                    return Ev((string)exprObj, it);
                object macroObj;
                if (dict.TryGetValue("macro", out macroObj) && macroObj is string)
                    return Macro((string)macroObj);
                object ifObj;
                if (dict.TryGetValue("if", out ifObj) && ifObj is string)
                {
                    object thenVal = null;
                    object elseVal = null;
                    dict.TryGetValue("then", out thenVal);
                    dict.TryGetValue("else", out elseVal);
                    return Value(Truthy(Ev((string)ifObj, it)) ? thenVal : elseVal, it);
                }
            }
            if (v is List<object>)
                return StoryJson.DeepCopy(v);
            return v;
        }

        public string Render(string tpl, object it = null)
        {
            if (string.IsNullOrEmpty(tpl) || !tpl.Contains("{{"))
                return tpl ?? "";
            List<KeyValuePair<bool, string>> parts;
            if (!_tpls.TryGetValue(tpl, out parts))
            {
                parts = new List<KeyValuePair<bool, string>>();
                string rest = tpl;
                while (true)
                {
                    int i = rest.IndexOf("{{", StringComparison.Ordinal);
                    if (i < 0)
                    {
                        parts.Add(new KeyValuePair<bool, string>(false, rest));
                        break;
                    }
                    int j = rest.IndexOf("}}", i, StringComparison.Ordinal);
                    if (j < 0)
                    {
                        parts.Add(new KeyValuePair<bool, string>(false, rest));
                        break;
                    }
                    parts.Add(new KeyValuePair<bool, string>(false, rest.Substring(0, i)));
                    parts.Add(new KeyValuePair<bool, string>(true, rest.Substring(i + 2, j - i - 2).Trim()));
                    rest = rest.Substring(j + 2);
                }
                _tpls[tpl] = parts;
            }
            var sb = new StringBuilder();
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                sb.Append(p.Key ? StoryJson.FormatValue(Ev(p.Value, it)) : p.Value);
            }
            return sb.ToString();
        }

        public List<object> Paras(object items, object it = null)
        {
            var outList = new List<object>();
            var list = items as List<object>;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                    Para(list[i], it, outList);
            }
            return outList;
        }

        private void Para(object item, object it, List<object> outList)
        {
            var s = item as string;
            if (s != null)
            {
                outList.Add(Render(s, it));
                return;
            }
            var dict = item as Dictionary<string, object>;
            if (dict == null) return;

            object partsObj;
            if (dict.TryGetValue("parts", out partsObj))
            {
                var partsList = partsObj as List<object>;
                if (partsList != null)
                {
                    object ifObj;
                    if (dict.TryGetValue("if", out ifObj) && ifObj is string && !Truthy(Ev((string)ifObj, it)))
                        return;
                    var sel = new List<object>();
                    for (int i = 0; i < partsList.Count; i++)
                        Para(partsList[i], it, sel);
                    object alwObj;
                    bool always = dict.TryGetValue("always", out alwObj) && Truthy(alwObj);
                    if (sel.Count == 0 && !always)
                        return;
                    object preObj, sepObj, sufObj;
                    string prefix = dict.TryGetValue("prefix", out preObj) && preObj is string ? Render((string)preObj, it) : "";
                    string sep = dict.TryGetValue("sep", out sepObj) && sepObj is string ? (string)sepObj : "";
                    string suffix = dict.TryGetValue("suffix", out sufObj) && sufObj is string ? Render((string)sufObj, it) : "";
                    outList.Add(prefix + Join(sel, sep) + suffix);
                    return;
                }
            }
            object exprObj;
            if (dict.TryGetValue("expr", out exprObj) && exprObj is string)
            {
                outList.Add(StoryJson.FormatValue(Ev((string)exprObj, it)));
                return;
            }
            object condObj;
            if (dict.TryGetValue("if", out condObj) && condObj is string)
            {
                if (Truthy(Ev((string)condObj, it)))
                {
                    object tVal;
                    if (dict.TryGetValue("t", out tVal))
                        Para(tVal, it, outList);
                }
                else
                {
                    object elseVal;
                    if (dict.TryGetValue("else", out elseVal))
                        Para(elseVal, it, outList);
                }
            }
        }

        public string TextOne(object item, object it = null)
        {
            var outList = new List<object>();
            Para(item, it, outList);
            return outList.Count > 0 ? StoryJson.FormatValue(outList[0]) : "";
        }

        // ---------- Effects ----------

        protected object Arg(List<object> op, int i, object it)
        {
            return i < op.Count ? Value(op[i], it) : null;
        }

        public void RunFx(object opsObj, object it = null)
        {
            var ops = opsObj as List<object>;
            if (ops == null) return;
            for (int idx = 0; idx < ops.Count; idx++)
            {
                var op = ops[idx] as List<object>;
                if (op == null || op.Count == 0) continue;
                string kind = StoryJson.FormatValue(op[0]);
                switch (kind)
                {
                    case "flag":
                    {
                        var flags = GetOrCreateDict(State, "flags");
                        string key = StoryJson.FormatValue(Arg(op, 1, it));
                        flags[key] = op.Count > 2 ? Arg(op, 2, it) : (object)true;
                        break;
                    }
                    case "set":
                    {
                        string key = StoryJson.FormatValue(op[1]);
                        State[key] = Arg(op, 2, it);
                        break;
                    }
                    case "add":
                    case "push":
                    case "push_all":
                    case "floor":
                    {
                        string key = StoryJson.FormatValue(op[1]);
                        if (!State.ContainsKey(key))
                        {
                            object nodeId = null;
                            State.TryGetValue("node", out nodeId);
                            Fail("effect " + kind + " on missing state key '" + key + "' at node " + StoryJson.FormatValue(nodeId));
                            continue;
                        }
                        if (kind == "add" || kind == "floor")
                        {
                            State[key] = AddOrFloor(kind == "add", State[key], Arg(op, 2, it));
                            break;
                        }
                        var target = State[key] as List<object>;
                        if (target == null)
                        {
                            object nodeId = null;
                            State.TryGetValue("node", out nodeId);
                            Fail("effect " + kind + " on state key '" + key + "', which is not a list, at node " + StoryJson.FormatValue(nodeId));
                            continue;
                        }
                        var arg = Arg(op, 2, it);
                        if (kind == "push")
                            target.Add(arg);
                        else if (arg is List<object>)
                            target.AddRange((List<object>)arg);
                        break;
                    }
                    case "if":
                    {
                        if (Truthy(Ev(StoryJson.FormatValue(op[1]), it)))
                            RunFx(op[2], it);
                        else if (op.Count > 3)
                            RunFx(op[3], it);
                        break;
                    }
                    case "do":
                    {
                        string macroName = StoryJson.FormatValue(op[1]);
                        var em = GetDict(Data, "effect_macros");
                        if (em == null || !em.ContainsKey(macroName))
                        {
                            object nodeId = null;
                            State.TryGetValue("node", out nodeId);
                            Fail("unknown effect macro '" + macroName + "' at node " + StoryJson.FormatValue(nodeId));
                            continue;
                        }
                        RunFx(em[macroName], it);
                        break;
                    }
                    case "cast":
                        CastEffect(op, it);
                        break;
                    default:
                        if (!OnEffect(op, it))
                            Fail("unknown effect " + kind);
                        break;
                }
            }
        }

        /// <summary>Whole numbers stay whole; a decimal on either side keeps the decimals.</summary>
        private static object AddOrFloor(bool add, object current, object amount)
        {
            if (!(current is double || current is float || amount is double || amount is float))
            {
                long a = StoryJson.AsLong(current);
                long b = StoryJson.AsLong(amount);
                return add ? a + b : Math.Max(a, b);
            }
            double x = StoryJson.AsDouble(current);
            double y = StoryJson.AsDouble(amount);
            return StoryJson.ToWholeNumbers(add ? x + y : Math.Max(x, y));
        }

        protected virtual bool OnEffect(List<object> op, object it) { return false; }

        // ---------- Choices ----------

        public List<Dictionary<string, object>> BuildChoices(Dictionary<string, object> n)
        {
            object spec = n["choices"];
            List<object> items = null;
            var specDict = spec as Dictionary<string, object>;
            if (specDict != null)
            {
                items = new List<object>();
                var cases = GetList(specDict, "cases");
                if (cases != null)
                {
                    for (int i = 0; i < cases.Count; i++)
                    {
                        var c = cases[i] as Dictionary<string, object>;
                        if (c == null) continue;
                        if (!c.ContainsKey("if") || Truthy(Ev(StoryJson.FormatValue(c["if"]))))
                        {
                            items = GetList(c, "choices") ?? new List<object>();
                            break;
                        }
                    }
                }
            }
            else
            {
                items = spec as List<object>;
            }

            var outList = new List<Dictionary<string, object>>();
            if (items == null) return outList;

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i] as Dictionary<string, object>;
                if (item == null) continue;
                object feObj;
                if (item.TryGetValue("foreach", out feObj) && feObj is string)
                {
                    var seq = Ev((string)feObj) as List<object>;
                    if (seq != null)
                    {
                        for (int j = 0; j < seq.Count; j++)
                        {
                            object x = seq[j];
                            outList.Add(new Dictionary<string, object>
                            {
                                { "item", item },
                                { "it", x },
                                { "t", TextOne(item["t"], x) }
                            });
                        }
                    }
                }
                else if (!item.ContainsKey("if") || Truthy(Ev(StoryJson.FormatValue(item["if"]))))
                {
                    outList.Add(new Dictionary<string, object>
                    {
                        { "item", item },
                        { "it", null },
                        { "t", TextOne(item["t"]) }
                    });
                }
            }
            return outList;
        }

        // ---------- Flow ----------

        public Dictionary<string, object> Enter(string id)
        {
            string to = OnRedirect(id);
            if (!string.IsNullOrEmpty(to) && to != id)
                return Enter(to);

            object nodeObj;
            var n = Nodes.TryGetValue(id, out nodeObj) ? nodeObj as Dictionary<string, object> : null;
            if (n == null)
            {
                object curNode = null;
                State.TryGetValue("node", out curNode);
                Fail("missing node '" + id + "' (entered from " + StoryJson.FormatValue(curNode) + ")");
                return new Dictionary<string, object>();
            }

            State["node"] = id;
            OnEntering(n);
            object withObj;
            if (n.TryGetValue("with", out withObj))
                State["with"] = StoryJson.DeepCopy(withObj);
            object enterFx;
            if (n.TryGetValue("enter", out enterFx))
                RunFx(enterFx);

            var v = new Dictionary<string, object>
            {
                { "id", id },
                { "scene", null },
                { "paras", new List<object>() },
                { "kind", null }
            };
            object sceneObj;
            if (n.TryGetValue("scene", out sceneObj) && sceneObj is string)
                v["scene"] = Render((string)sceneObj);

            OnViewOpen(n, v);
            var renderedScene = v["scene"] as string;
            if (!string.IsNullOrEmpty(renderedScene))
                LogLine("\n== " + renderedScene + " ==");

            object endObj;
            bool isEnding = n.TryGetValue("ending", out endObj) && Truthy(endObj);
            if (isEnding)
            {
                State["ending"] = id;
                v["kind"] = "ending";
                object nameObj;
                string endName = n.TryGetValue("name", out nameObj) ? StoryJson.FormatValue(nameObj) : "";
                v["name"] = endName;
                object txtObj;
                var ps = Paras(n.TryGetValue("text", out txtObj) ? txtObj : null);
                v["paras"] = ps;
                object gObj;
                object g = n.TryGetValue("growth", out gObj) ? gObj : null;
                v["growth"] = g != null ? (g is string ? Render((string)g) : TextOne(g)) : "";
                for (int i = 0; i < ps.Count; i++)
                    LogLine(StoryJson.FormatValue(ps[i]));
                LogLine("[ENDING: " + endName + "]");
                OpenView(v);
                return v;
            }

            object bodyTxt;
            var bodyParas = Paras(n.TryGetValue("text", out bodyTxt) ? bodyTxt : null);
            v["paras"] = bodyParas;
            for (int i = 0; i < bodyParas.Count; i++)
                LogLine(StoryJson.FormatValue(bodyParas[i]));

            OnViewBody(n, v);
            if (n.ContainsKey("choices"))
            {
                v["kind"] = "choices";
                var built = BuildChoices(n);
                var views = new List<object>(built.Count);
                for (int i = 0; i < built.Count; i++)
                    views.Add(OnChoiceView(built[i]));
                v["choices"] = views;
            }
            else
            {
                OnViewKind(n, v);
            }
            OpenView(v);
            return v;
        }

        public virtual Dictionary<string, object> Choose(Dictionary<string, object> s, int i)
        {
            State = s;
            string nodeId = StoryJson.FormatValue(State["node"]);
            var built = BuildChoices((Dictionary<string, object>)Nodes[nodeId]);
            if (i < 0 || i >= built.Count)
            {
                Fail("choice " + i + " out of range at node " + nodeId + " (" + built.Count + " choices)");
                return new Dictionary<string, object>();
            }
            var c = built[i];
            LogLine("> " + StoryJson.FormatValue(c["t"]));
            var item = (Dictionary<string, object>)c["item"];
            object it = c["it"];
            object fxObj;
            if (item.TryGetValue("fx", out fxObj))
                RunFx(fxObj, it);
            object replyObj;
            if (item.TryGetValue("reply", out replyObj))
            {
                var rep = Paras(replyObj, it);
                for (int r = 0; r < rep.Count; r++)
                {
                    string line = StoryJson.FormatValue(rep[r]);
                    LogLine(line);
                    AddReaction(WaitingCount(), "", "reply", line);
                }
            }
            string nextId = StoryJson.FormatValue(Value(item["next"], it));
            return Enter(nextId);
        }

        protected virtual string OnRedirect(string id) { return ""; }
        protected virtual void OnEntering(Dictionary<string, object> n) { }
        protected virtual void OnViewOpen(Dictionary<string, object> n, Dictionary<string, object> v) { }
        protected virtual void OnViewBody(Dictionary<string, object> n, Dictionary<string, object> v) { }
        protected virtual void OnViewKind(Dictionary<string, object> n, Dictionary<string, object> v) { }
        protected virtual Dictionary<string, object> OnChoiceView(Dictionary<string, object> c)
        {
            return new Dictionary<string, object> { { "t", c["t"] } };
        }

        // ---------- Cast ----------

        public Dictionary<string, object> NewCast()
        {
            var outDict = new Dictionary<string, object>();
            var cast = GetDict(Data, "cast");
            if (cast == null) return outDict;
            foreach (var kv in cast)
            {
                var p = new Dictionary<string, object>
                {
                    { "knows", new Dictionary<string, object>() },
                    { "feels", new Dictionary<string, object>() },
                    { "memory", new List<object>() },
                    { "owes", new List<object>() },
                    { "state", new Dictionary<string, object>() }
                };
                var def = kv.Value as Dictionary<string, object>;
                var start = def != null ? GetDict(def, "start") : null;
                if (start != null)
                {
                    foreach (var sk in start)
                    {
                        if (!CastKeys.Contains(sk.Key))
                        {
                            Fail("cast " + kv.Key + ": unknown start key '" + sk.Key + "'");
                            continue;
                        }
                        p[sk.Key] = StoryJson.DeepCopy(sk.Value);
                    }
                }
                outDict[kv.Key] = p;
            }
            return outDict;
        }

        private Dictionary<string, object> Member(object whoObj)
        {
            string who = StoryJson.FormatValue(whoObj);
            var cast = GetDict(State, "cast");
            object pObj;
            if (cast != null && cast.TryGetValue(who, out pObj))
            {
                var p = pObj as Dictionary<string, object>;
                if (p != null) return p;
            }
            object nodeId = null;
            State.TryGetValue("node", out nodeId);
            Fail("unknown cast member '" + who + "' at node " + StoryJson.FormatValue(nodeId));
            return new Dictionary<string, object>
            {
                { "knows", new Dictionary<string, object>() },
                { "feels", new Dictionary<string, object>() },
                { "memory", new List<object>() },
                { "owes", new List<object>() },
                { "state", new Dictionary<string, object>() }
            };
        }

        public bool Knows(string who, string fact) { return GetDict(Member(who), "knows").ContainsKey(fact); }
        public object Belief(string who, string fact)
        {
            object val;
            return GetDict(Member(who), "knows").TryGetValue(fact, out val) ? val : null;
        }
        public long Feels(string who, string other)
        {
            object val;
            return GetDict(Member(who), "feels").TryGetValue(other, out val) ? StoryJson.AsLong(val) : 0L;
        }
        public bool Recalls(string who, string tag) { return ListContains(GetList(Member(who), "memory"), tag); }
        public bool Owes(string who, string task) { return ListContains(GetList(Member(who), "owes"), task); }
        public object StateOf(string who, string key)
        {
            object val;
            return GetDict(Member(who), "state").TryGetValue(key, out val) ? val : null;
        }

        private void CastEffect(List<object> op, object it)
        {
            string verb = op.Count > 1 ? StoryJson.FormatValue(op[1]) : null;
            if (verb == "notice")
            {
                string evName = StoryJson.FormatValue(Arg(op, 2, it));
                var cast = GetDict(Data, "cast") ?? new Dictionary<string, object>();
                List<object> targets;
                if (op.Count > 3)
                {
                    targets = Arg(op, 3, it) as List<object> ?? new List<object>();
                }
                else
                {
                    targets = new List<object>(cast.Count);
                    foreach (var k in cast.Keys) targets.Add(k);
                }
                for (int i = 0; i < targets.Count; i++)
                {
                    string id = StoryJson.FormatValue(targets[i]);
                    var def = GetDict(cast, id);
                    var on = def != null ? GetDict(def, "on") : null;
                    var rules = on != null ? GetList(on, evName) : null;
                    if (rules == null) continue;
                    for (int r = 0; r < rules.Count; r++)
                    {
                        var rule = rules[r] as Dictionary<string, object>;
                        if (rule == null) continue;
                        if (!rule.ContainsKey("if") || Truthy(Ev(StoryJson.FormatValue(rule["if"]), id)))
                        {
                            // This rule's effects can make others react. On screen its own lines come first.
                            int at = WaitingCount();
                            object fxObj;
                            if (rule.TryGetValue("fx", out fxObj))
                                RunFx(fxObj, id);
                            object sayObj;
                            if (rule.TryGetValue("say", out sayObj))
                            {
                                var lines = Paras(sayObj, id);
                                for (int l = 0; l < lines.Count; l++)
                                {
                                    string line = StoryJson.FormatValue(lines[l]);
                                    LogLine(line);
                                    AddReaction(at + l, id, evName, line);
                                }
                            }
                            break;
                        }
                    }
                }
                return;
            }

            object who = Arg(op, 2, it);
            var ws = who as string;
            if (ws != null && ws == "self") who = it;
            var p = Member(who);
            object keyObj = Arg(op, 3, it);
            string key = StoryJson.FormatValue(keyObj);
            switch (verb)
            {
                case "learn":
                    GetDict(p, "knows")[key] = op.Count > 4 ? Arg(op, 4, it) : (object)true;
                    break;
                case "forget":
                    GetDict(p, "knows").Remove(key);
                    break;
                case "feel":
                {
                    string other = key == "self" ? StoryJson.FormatValue(it) : key;
                    var feels = GetDict(p, "feels");
                    object curObj;
                    long cur = feels.TryGetValue(other, out curObj) ? StoryJson.AsLong(curObj) : 0L;
                    feels[other] = cur + StoryJson.AsLong(Arg(op, 4, it));
                    break;
                }
                case "remember":
                {
                    var mem = GetList(p, "memory");
                    if (!ListContains(mem, keyObj)) mem.Add(keyObj);
                    break;
                }
                case "owe":
                {
                    var owes = GetList(p, "owes");
                    if (!ListContains(owes, keyObj)) owes.Add(keyObj);
                    break;
                }
                case "settle":
                    RemoveFirstEqual(GetList(p, "owes"), keyObj);
                    break;
                case "set":
                    GetDict(p, "state")[key] = Arg(op, 4, it);
                    break;
                default:
                {
                    object nodeId = null;
                    State.TryGetValue("node", out nodeId);
                    Fail("unknown cast verb '" + verb + "' at node " + StoryJson.FormatValue(nodeId));
                    break;
                }
            }
        }

        // ---------- Static Check ----------

        public List<string> CheckRefs()
        {
            var outList = new List<string>();
            foreach (var kv in Nodes)
                CheckItem(kv.Value, "node " + kv.Key, outList);
            var em = GetDict(Data, "effect_macros");
            if (em != null)
            {
                foreach (var kv in em)
                    CheckItem(kv.Value, "effect macro " + kv.Key, outList);
            }
            var cast = GetDict(Data, "cast");
            if (cast != null)
            {
                foreach (var kv in cast)
                {
                    var def = kv.Value as Dictionary<string, object>;
                    var on = def != null ? GetDict(def, "on") : null;
                    if (on != null)
                        CheckItem(on, "cast member " + kv.Key, outList);
                }
            }
            return outList;
        }

        private void CheckItem(object item, string where, List<string> outList)
        {
            var dict = item as Dictionary<string, object>;
            if (dict != null)
            {
                object nextObj;
                if (dict.TryGetValue("next", out nextObj) && nextObj is string && !Nodes.ContainsKey((string)nextObj))
                    outList.Add(where + ": choice goes to missing node '" + (string)nextObj + "'");
                foreach (var kv in dict)
                {
                    if ((kv.Key == "if" || kv.Key == "expr" || kv.Key == "foreach") && kv.Value is string)
                        CheckExpr((string)kv.Value, where, outList);
                    CheckItem(kv.Value, where, outList);
                }
                return;
            }
            var list = item as List<object>;
            if (list != null)
            {
                if (list.Count > 1 && list[0] is string && list[1] is string)
                {
                    var em = GetDict(Data, "effect_macros");
                    if ((string)list[0] == "do" && (em == null || !em.ContainsKey((string)list[1])))
                        outList.Add(where + ": unknown effect macro '" + (string)list[1] + "'");
                }
                if (list.Count > 2 && StoryJson.FormatValue(list[0]) == "cast" && list[1] is string && (string)list[1] != "notice" && list[2] is string)
                {
                    string verb = (string)list[1];
                    string who = (string)list[2];
                    var cast = GetDict(Data, "cast");
                    if (!CastVerbs.Contains(verb))
                        outList.Add(where + ": unknown cast verb '" + verb + "'");
                    else if (who != "self" && (cast == null || !cast.ContainsKey(who)))
                        outList.Add(where + ": unknown cast member '" + who + "'");
                }
                for (int i = 0; i < list.Count; i++)
                    CheckItem(list[i], where, outList);
                return;
            }
            var src = item as string;
            if (src != null)
            {
                int at = 0;
                while (true)
                {
                    int i = src.IndexOf("{{", at, StringComparison.Ordinal);
                    if (i < 0) break;
                    int j = src.IndexOf("}}", i, StringComparison.Ordinal);
                    if (j < 0)
                    {
                        outList.Add(where + ": unclosed {{ in '" + src + "'");
                        break;
                    }
                    CheckExpr(src.Substring(i + 2, j - i - 2).Trim(), where, outList);
                    at = j + 2;
                }
            }
        }

        private void CheckExpr(string src, string where, List<string> outList)
        {
            StoryExpression parsed;
            string err;
            if (!StoryExpression.TryParse(src, out parsed, out err))
            {
                outList.Add(where + ": expression does not parse: '" + src + "' (" + err + ")");
                return;
            }
            var checks = new[]
            {
                new KeyValuePair<string, string>("m", "macros"),
                new KeyValuePair<string, string>("table", "tables"),
                new KeyValuePair<string, string>("keys", "")
            };
            for (int c = 0; c < checks.Length; c++)
            {
                var fn = checks[c].Key;
                var section = checks[c].Value;
                var rx = new Regex("\\b" + fn + "\\(\\s*'([^']*)'");
                var matches = rx.Matches(src);
                for (int m = 0; m < matches.Count; m++)
                {
                    string name = matches[m].Groups[1].Value;
                    var home = section != "" ? (GetDict(Data, section) ?? new Dictionary<string, object>()) : Data;
                    if (fn == "table" && !home.ContainsKey(name) && GetDict(Data, name) != null)
                        continue;
                    if (!home.ContainsKey(name))
                        outList.Add(where + ": unknown " + fn + " '" + name + "' in '" + src + "'");
                }
            }
        }

        // ---------- Saves ----------

        public string ToSave(Dictionary<string, object> extra = null)
        {
            var envelope = new Dictionary<string, object>
            {
                { "gamekit_save", (long)SaveFormat },
                { "story", StoryName },
                { "version", (long)SaveVersion },
                { "state", State },
                { "extra", extra ?? new Dictionary<string, object>() }
            };
            return StoryJson.Stringify(envelope, true);
        }

        public Dictionary<string, object> FromSave(string text)
        {
            object parsed;
            string err;
            if (!StoryJson.TryParse(text, out parsed, out err))
            {
                Fail("not a save for " + StoryName);
                return null;
            }
            var d = parsed as Dictionary<string, object>;
            object fmtObj, storyObj;
            if (d == null || !d.TryGetValue("gamekit_save", out fmtObj) || StoryJson.AsLong(fmtObj, -1) != SaveFormat ||
                !d.TryGetValue("story", out storyObj) || !(storyObj is string) || (string)storyObj != StoryName)
            {
                Fail("not a save for " + StoryName);
                return null;
            }
            object verObj;
            int version = (int)StoryJson.AsLong(d.TryGetValue("version", out verObj) ? verObj : (object)0L);
            if (version > SaveVersion)
            {
                Fail("save version " + version + " is newer than this game (" + SaveVersion + ")");
                return null;
            }
            object stateObj;
            var state = d.TryGetValue("state", out stateObj) ? stateObj as Dictionary<string, object> : null;
            if (state == null)
            {
                Fail("save has no state");
                return null;
            }
            if (version < SaveVersion)
            {
                state = Migrate(state, version);
                if (state == null)
                {
                    Fail("could not migrate save version " + version);
                    return null;
                }
            }
            State = state;
            object extraObj;
            var extraDict = d.TryGetValue("extra", out extraObj) ? extraObj as Dictionary<string, object> : null;
            return extraDict ?? new Dictionary<string, object>();
        }

        public bool SaveFile(string path, Dictionary<string, object> extra = null)
        {
            try
            {
                File.WriteAllText(path, ToSave(extra), new UTF8Encoding(false));
                return true;
            }
            catch (Exception)
            {
                Fail("cannot write " + path);
                return false;
            }
        }

        public Dictionary<string, object> LoadFile(string path)
        {
            if (!File.Exists(path))
            {
                Fail("no save at " + path);
                return null;
            }
            return FromSave(File.ReadAllText(path, Encoding.UTF8));
        }

        protected virtual Dictionary<string, object> Migrate(Dictionary<string, object> state, int fromVersion) { return state; }

        // ---------- Internal Utilities ----------

        private static Dictionary<string, object> GetDict(Dictionary<string, object> parent, string key)
        {
            if (parent == null) return null;
            object val;
            return parent.TryGetValue(key, out val) ? val as Dictionary<string, object> : null;
        }

        private static Dictionary<string, object> GetOrCreateDict(Dictionary<string, object> parent, string key)
        {
            var d = GetDict(parent, key);
            if (d == null)
            {
                d = new Dictionary<string, object>();
                parent[key] = d;
            }
            return d;
        }

        private static List<object> GetList(Dictionary<string, object> parent, string key)
        {
            if (parent == null) return null;
            object val;
            return parent.TryGetValue(key, out val) ? val as List<object> : null;
        }

        private static bool ListContains(List<object> list, object target)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
                if (StoryJson.DeepEquals(list[i], target)) return true;
            return false;
        }

        private static void RemoveFirstEqual(List<object> list, object target)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (StoryJson.DeepEquals(list[i], target))
                {
                    list.RemoveAt(i);
                    return;
                }
            }
        }

        private sealed class RunnerEvalContext : StoryExpression.IEvalContext
        {
            private readonly StoryRunner _r;
            private readonly object _it;
            private readonly object _a;
            private readonly object _b;

            public RunnerEvalContext(StoryRunner runner, object it, object a, object b)
            {
                _r = runner;
                _it = it;
                _a = a;
                _b = b;
            }

            public bool IsTruthy(object value) { return _r.Truthy(value); }

            public bool TryGetVariable(string name, out object value)
            {
                if (name == "it") { value = _it; return true; }
                if (name == "a") { value = _a; return true; }
                if (name == "b") { value = _b; return true; }
                for (int i = 0; i < _r.StateInputs.Count; i++)
                {
                    if (_r.StateInputs[i] == name)
                    {
                        _r.State.TryGetValue(name, out value);
                        return true;
                    }
                }
                value = null;
                return false;
            }

            public bool TryCallMethod(string name, object[] args, out object result, out string error)
            {
                error = null;
                result = null;
                switch (name)
                {
                    case "truthy": result = _r.Truthy(args.Length > 0 ? args[0] : null); return true;
                    case "has": result = _r.Has(StoryJson.FormatValue(args[0])); return true;
                    case "has_flag": result = _r.HasFlag(StoryJson.FormatValue(args[0])); return true;
                    case "flag": result = _r.Flag(StoryJson.FormatValue(args[0])); return true;
                    case "table": result = _r.Table(StoryJson.FormatValue(args[0]), args.Length > 1 ? args[1] : null); return true;
                    case "keys": result = _r.Keys(StoryJson.FormatValue(args[0])); return true;
                    case "pick": result = _r.Pick(args[0], args[1], args[2]); return true;
                    case "join": result = _r.Join(args[0] as List<object>, StoryJson.FormatValue(args[1])); return true;
                    case "without": result = _r.Without(args[0] as List<object>, args[1]); return true;
                    case "without_all": result = _r.WithoutAll(args[0] as List<object>, args[1] as List<object>); return true;
                    case "compact": result = _r.Compact(args[0] as List<object>); return true;
                    case "concat": result = _r.Concat(args[0] as List<object>, args[1] as List<object>); return true;
                    case "m":
                        result = _r.Macro(
                            StoryJson.FormatValue(args[0]),
                            args.Length > 1 ? args[1] : null,
                            args.Length > 2 ? args[2] : null);
                        return true;
                    case "knows": result = _r.Knows(StoryJson.FormatValue(args[0]), StoryJson.FormatValue(args[1])); return true;
                    case "belief": result = _r.Belief(StoryJson.FormatValue(args[0]), StoryJson.FormatValue(args[1])); return true;
                    case "feels": result = _r.Feels(StoryJson.FormatValue(args[0]), StoryJson.FormatValue(args[1])); return true;
                    case "recalls": result = _r.Recalls(StoryJson.FormatValue(args[0]), StoryJson.FormatValue(args[1])); return true;
                    case "owes": result = _r.Owes(StoryJson.FormatValue(args[0]), StoryJson.FormatValue(args[1])); return true;
                    case "state_of": result = _r.StateOf(StoryJson.FormatValue(args[0]), StoryJson.FormatValue(args[1])); return true;
                    case "str": result = StoryJson.FormatValue(args.Length > 0 ? args[0] : ""); return true;
                    case "int": result = StoryJson.AsLong(args.Length > 0 ? args[0] : 0L); return true;
                    case "min":
                    case "mini":
                        result = Math.Min(StoryJson.AsLong(args[0]), StoryJson.AsLong(args[1])); return true;
                    case "max":
                    case "maxi":
                        result = Math.Max(StoryJson.AsLong(args[0]), StoryJson.AsLong(args[1])); return true;
                    case "abs":
                        result = Math.Abs(StoryJson.AsLong(args[0])); return true;
                    case "clamp":
                    case "clampi":
                        result = Math.Max(StoryJson.AsLong(args[1]), Math.Min(StoryJson.AsLong(args[2]), StoryJson.AsLong(args[0]))); return true;
                }
                return _r.TryCallCustomMethod(name, args, out result, out error);
            }
        }
    }
}
