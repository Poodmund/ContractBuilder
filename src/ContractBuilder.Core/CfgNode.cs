using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ContractBuilder.Core
{
    /// <summary>
    /// A small, dependency-free implementation of KSP's ConfigNode text format.
    /// Used so the converter can run (and be tested) outside the game.
    /// </summary>
    public sealed class CfgNode
    {
        public string Name;
        public readonly List<KeyValuePair<string, string>> Values = new List<KeyValuePair<string, string>>();
        public readonly List<CfgNode> Nodes = new List<CfgNode>();

        public CfgNode(string name)
        {
            Name = name ?? "";
        }

        // ---------- Reading ----------

        public string GetValue(string key, string fallback = null)
        {
            for (int i = 0; i < Values.Count; i++)
            {
                if (Values[i].Key == key) return Values[i].Value;
            }
            return fallback;
        }

        public List<string> GetValues(string key)
        {
            var result = new List<string>();
            for (int i = 0; i < Values.Count; i++)
            {
                if (Values[i].Key == key) result.Add(Values[i].Value);
            }
            return result;
        }

        public bool HasValue(string key)
        {
            return GetValue(key) != null;
        }

        /// <summary>A deep copy.</summary>
        public CfgNode Copy()
        {
            var c = new CfgNode(Name);
            c.Values.AddRange(Values);
            foreach (var n in Nodes) c.Nodes.Add(n.Copy());
            return c;
        }

        /// <summary>Removes every value with this key.</summary>
        public void RemoveValue(string key)
        {
            Values.RemoveAll(kv => kv.Key == key);
        }

        public bool GetBool(string key, bool fallback = false)
        {
            string v = GetValue(key);
            bool b;
            return v != null && bool.TryParse(v.Trim(), out b) ? b : fallback;
        }

        public double GetDouble(string key, double fallback = 0.0)
        {
            string v = GetValue(key);
            double d;
            return v != null && double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : fallback;
        }

        public CfgNode GetNode(string name)
        {
            for (int i = 0; i < Nodes.Count; i++)
            {
                if (Nodes[i].Name == name) return Nodes[i];
            }
            return null;
        }

        public List<CfgNode> GetNodes(string name)
        {
            var result = new List<CfgNode>();
            for (int i = 0; i < Nodes.Count; i++)
            {
                if (Nodes[i].Name == name) result.Add(Nodes[i]);
            }
            return result;
        }

        // ---------- Building ----------

        public CfgNode AddValue(string key, string value)
        {
            Values.Add(new KeyValuePair<string, string>(key, value ?? ""));
            return this;
        }

        public CfgNode AddValue(string key, double value)
        {
            return AddValue(key, FormatNumber(value));
        }

        public CfgNode AddValue(string key, int value)
        {
            return AddValue(key, value.ToString(CultureInfo.InvariantCulture));
        }

        public CfgNode AddValue(string key, bool value)
        {
            return AddValue(key, value ? "true" : "false");
        }

        public CfgNode SetValue(string key, string value)
        {
            for (int i = 0; i < Values.Count; i++)
            {
                if (Values[i].Key == key)
                {
                    Values[i] = new KeyValuePair<string, string>(key, value);
                    return this;
                }
            }
            return AddValue(key, value);
        }

        public CfgNode AddNode(string name)
        {
            var n = new CfgNode(name);
            Nodes.Add(n);
            return n;
        }

        public CfgNode AddNode(CfgNode node)
        {
            Nodes.Add(node);
            return node;
        }

        public static string FormatNumber(double value)
        {
            if (Math.Abs(value - Math.Round(value)) < 1e-9 && Math.Abs(value) < 1e15)
            {
                return ((long)Math.Round(value)).ToString(CultureInfo.InvariantCulture);
            }
            return value.ToString("0.######", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Makes free text safe to store as a single config value: no line breaks,
        /// no braces and no "//" (which KSP would treat as the start of a comment).
        /// </summary>
        public static string SanitizeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (c == '\r') continue;
                if (c == '\n') { sb.Append(' '); continue; }
                if (c == '{') { sb.Append('('); continue; }
                if (c == '}') { sb.Append(')'); continue; }
                sb.Append(c);
            }
            string s = sb.ToString();
            while (s.Contains("//")) s = s.Replace("//", "/ /");
            return s.Trim();
        }

        // ---------- Parsing ----------

        public static CfgNode Load(string path)
        {
            return Parse(File.ReadAllText(path, Encoding.UTF8));
        }

        /// <summary>Parses config text. Returns a nameless root node holding the top-level nodes.</summary>
        public static CfgNode Parse(string text)
        {
            var root = new CfgNode("");
            var stack = new Stack<CfgNode>();
            stack.Push(root);
            string pendingName = null;

            if (text.Length > 0 && text[0] == '﻿') text = text.Substring(1);
            string[] lines = text.Split('\n');

            foreach (string raw in lines)
            {
                string line = raw;
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                if (comment >= 0) line = line.Substring(0, comment);
                line = line.Trim();

                while (line.Length > 0)
                {
                    if (line[0] == '{')
                    {
                        var n = new CfgNode(pendingName ?? "");
                        stack.Peek().Nodes.Add(n);
                        stack.Push(n);
                        pendingName = null;
                        line = line.Substring(1).Trim();
                    }
                    else if (line[0] == '}')
                    {
                        if (stack.Count > 1) stack.Pop();
                        line = line.Substring(1).Trim();
                    }
                    else
                    {
                        int eq = line.IndexOf('=');
                        int brace = line.IndexOfAny(new[] { '{', '}' });
                        if (eq >= 0 && (brace < 0 || eq < brace))
                        {
                            // A value runs to the end of the line, except for a trailing '}' that closes a node
                            string key = line.Substring(0, eq).Trim();
                            string value = line.Substring(eq + 1).Trim();
                            string rest = "";
                            int close = value.IndexOf('}');
                            if (close >= 0 && value.IndexOf('{') < 0)
                            {
                                rest = value.Substring(close);
                                value = value.Substring(0, close).Trim();
                            }
                            stack.Peek().Values.Add(new KeyValuePair<string, string>(key, value));
                            line = rest;
                        }
                        else if (brace >= 0)
                        {
                            pendingName = line.Substring(0, brace).Trim();
                            line = line.Substring(brace);
                        }
                        else
                        {
                            pendingName = line;
                            line = "";
                        }
                    }
                }
            }
            return root;
        }

        // ---------- Writing ----------

        public override string ToString()
        {
            var sb = new StringBuilder();
            Write(sb, 0);
            return sb.ToString();
        }

        public void Write(StringBuilder sb, int indent)
        {
            string pad = new string('\t', indent);
            sb.Append(pad).Append(Name).Append("\r\n");
            sb.Append(pad).Append("{\r\n");
            foreach (var kv in Values)
            {
                sb.Append(pad).Append('\t').Append(kv.Key).Append(" = ").Append(kv.Value).Append("\r\n");
            }
            foreach (var n in Nodes)
            {
                n.Write(sb, indent + 1);
            }
            sb.Append(pad).Append("}\r\n");
        }
    }
}
