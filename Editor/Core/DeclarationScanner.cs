using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal sealed class DeclarationScanner
    {
        private enum BlockKind
        {
            Namespace,
            Type,
            Enum,
            Property,
            Code,
            Initializer,
        }

        private sealed class Block
        {
            public Block(BlockKind kind, int savedHeaderStart)
            {
                Kind = kind;
                SavedHeaderStart = savedHeaderStart;
                NamespaceName = string.Empty;
            }

            public BlockKind Kind { get; }

            public int SavedHeaderStart { get; }

            public TypeModel Type { get; set; }

            public string NamespaceName { get; set; }
        }

        private static readonly Regex TypeRegex = new Regex(
            @"\b(class|struct|interface|enum|record)\s+(?:(?:struct|class)\s+)?(@?[A-Za-z_]\w*)",
            RegexOptions.Compiled);

        private static readonly Regex NamespaceRegex = new Regex(@"^namespace\s+([A-Za-z_][\w.]*)$", RegexOptions.Compiled);
        private static readonly Regex WhereRegex = new Regex(@"\bwhere\b", RegexOptions.Compiled);

        private static readonly HashSet<string> Modifiers = new HashSet<string>
        {
            "public", "private", "protected", "internal", "static", "readonly", "const", "volatile", "new", "override",
            "virtual", "abstract", "sealed", "async", "extern", "unsafe", "partial", "required", "ref", "event",
            "delegate", "implicit", "explicit", "fixed",
        };

        private static readonly HashSet<string> ParameterModifiers = new HashSet<string>
        {
            "ref", "out", "in", "params", "this", "scoped", "readonly",
        };

        private readonly SourceText _source;
        private readonly string _text;
        private readonly FileModel _model = new FileModel();
        private readonly List<Block> _stack = new List<Block>();
        private int _headerStart;
        private int _roundDepth;
        private int _squareDepth;
        private string _fileNamespace = string.Empty;

        public DeclarationScanner(SourceText source)
        {
            _source = source;
            _text = source.CleanText;
        }

        private Block Current
        {
            get { return _stack.Count > 0 ? _stack[_stack.Count - 1] : null; }
        }

        public FileModel Scan()
        {
            for (int i = 0; i < _text.Length; i++)
            {
                Step(i);
            }

            return _model;
        }

        private static int CountLeadingModifiers(List<string> tokens)
        {
            int count = 0;

            while (count < tokens.Count && Modifiers.Contains(tokens[count]))
            {
                count++;
            }

            return count;
        }

        private static bool HasOnlyModifiers(string text)
        {
            List<string> tokens = HeaderParser.SplitTokens(text);
            return CountLeadingModifiers(tokens) == tokens.Count;
        }

        private static void ReadBases(TypeModel type, string rest)
        {
            int colon = HeaderParser.FindTopLevel(rest, ':');

            if (colon < 0)
                return;

            string list = rest.Substring(colon + 1);
            Match where = WhereRegex.Match(list);

            if (where.Success)
                list = list.Substring(0, where.Index);

            foreach (string part in HeaderParser.SplitTopLevel(list, ','))
            {
                string name = part.Trim();
                int paren = name.IndexOf('(');

                if (paren >= 0)
                    name = name.Substring(0, paren);

                name = HeaderParser.GetLastSegment(HeaderParser.StripGeneric(name).Trim());

                if (name.Length > 0)
                    type.Bases.Add(name);
            }
        }

        private static void ReadParameters(MethodModel method, string text)
        {
            if (text.Trim().Length == 0)
                return;

            foreach (string part in HeaderParser.SplitTopLevel(text, ','))
            {
                string declaration = HeaderParser.StripAttributes(part, out string _, out int _);
                List<string> tokens = HeaderParser.SplitTokens(HeaderParser.CutAtAssign(declaration));
                tokens.RemoveAll(ParameterModifiers.Contains);

                if (tokens.Count < 2)
                    continue;

                string name = tokens[tokens.Count - 1];

                if (HeaderParser.IsIdentifier(name) == false)
                    continue;

                string typeName = string.Join(" ", tokens.GetRange(0, tokens.Count - 1));
                method.Parameters.Add(new ParameterModel(name, typeName));
            }
        }

        private void Step(int index)
        {
            char c = _text[index];

            if (TryTrackNesting(c))
                return;

            if (_roundDepth > 0 || _squareDepth > 0)
                return;

            switch (c)
            {
                case '{':
                    OpenBlock(index);
                    break;
                case '}':
                    CloseBlock(index);
                    break;
                case ';':
                    EndStatement(index);
                    break;
            }
        }

        private bool TryTrackNesting(char c)
        {
            switch (c)
            {
                case '(':
                    _roundDepth++;
                    return true;
                case ')':
                    if (_roundDepth > 0)
                        _roundDepth--;

                    return true;
                case '[':
                    _squareDepth++;
                    return true;
                case ']':
                    if (_squareDepth > 0)
                        _squareDepth--;

                    return true;
                default:
                    return false;
            }
        }

        private string GetCurrentNamespace()
        {
            List<string> names = new List<string>();

            foreach (Block block in _stack)
            {
                if (block.Kind == BlockKind.Namespace)
                    names.Add(block.NamespaceName);
            }

            return names.Count > 0 ? string.Join(".", names) : _fileNamespace;
        }

        private TypeModel GetCurrentType()
        {
            for (int i = _stack.Count - 1; i >= 0; i--)
            {
                if (_stack[i].Type != null)
                    return _stack[i].Type;
            }

            return null;
        }

        private int GetLineAt(int offset)
        {
            return _source.GetLineOf(offset) + 1;
        }

        private void OpenBlock(int index)
        {
            string raw = _text.Substring(_headerStart, index - _headerStart);
            Block block = Classify(raw, _headerStart, index);
            _stack.Add(block);
            _headerStart = index + 1;
        }

        private void CloseBlock(int index)
        {
            if (_stack.Count == 0)
            {
                _headerStart = index + 1;
                return;
            }

            Block block = Current;
            _stack.RemoveAt(_stack.Count - 1);

            if (block.Type != null)
                block.Type.BodyEnd = index;

            _headerStart = block.Kind == BlockKind.Initializer ? block.SavedHeaderStart : index + 1;
        }

        private void EndStatement(int index)
        {
            Block current = Current;
            string raw = _text.Substring(_headerStart, index - _headerStart);
            int rawStart = _headerStart;
            _headerStart = index + 1;

            if (current == null || current.Kind == BlockKind.Namespace)
            {
                ReadTopLevelStatement(raw, rawStart);
                return;
            }

            if (current.Kind == BlockKind.Type)
                ReadMemberStatement(current.Type, raw, rawStart);
        }

        private Block Classify(string raw, int rawStart, int braceIndex)
        {
            Block parent = Current;
            BlockKind parentKind = parent == null ? BlockKind.Namespace : parent.Kind;

            if (parentKind != BlockKind.Namespace && parentKind != BlockKind.Type)
                return new Block(BlockKind.Code, rawStart);

            string header = HeaderParser.StripAttributes(raw, out string attributes, out int start);
            int offset = rawStart + start;
            Match namespaceMatch = NamespaceRegex.Match(header);

            if (namespaceMatch.Success)
                return OpenNamespace(namespaceMatch.Groups[1].Value, offset, braceIndex, rawStart);

            TypeModel type = TryReadType(header, attributes, offset);

            if (type != null)
                return OpenType(type, braceIndex, rawStart);

            if (parentKind != BlockKind.Type)
                return new Block(BlockKind.Code, rawStart);

            return OpenMember(parent.Type, header, attributes, offset, braceIndex, rawStart);
        }

        private Block OpenNamespace(string name, int offset, int braceIndex, int rawStart)
        {
            _model.Namespaces.Add(new NamespaceModel(name, GetLineAt(offset), braceIndex));
            return new Block(BlockKind.Namespace, rawStart) { NamespaceName = name };
        }

        private Block OpenType(TypeModel type, int braceIndex, int rawStart)
        {
            type.BodyStart = braceIndex;
            BlockKind kind = type.Kind == "enum" ? BlockKind.Enum : BlockKind.Type;
            return new Block(kind, rawStart) { Type = type };
        }

        private Block OpenMember(TypeModel owner, string header, string attributes, int offset, int braceIndex, int rawStart)
        {
            bool isInitializer = HeaderParser.FindAssign(header) >= 0 || HeaderParser.FindArrow(header) >= 0;

            if (isInitializer)
                return new Block(BlockKind.Initializer, rawStart);

            int paren = HeaderParser.FindTopLevel(header, '(');

            if (paren >= 0)
            {
                AddMethod(owner, header, attributes, paren, offset, braceIndex);
                return new Block(BlockKind.Code, rawStart);
            }

            AddProperty(owner, header, attributes, offset);
            return new Block(BlockKind.Property, rawStart);
        }

        private TypeModel TryReadType(string header, string attributes, int offset)
        {
            Match match = TypeRegex.Match(header);

            if (match.Success == false)
                return null;

            if (HasOnlyModifiers(header.Substring(0, match.Index)) == false)
                return null;

            Group nameGroup = match.Groups[2];
            TypeModel type = new TypeModel(nameGroup.Value, match.Groups[1].Value, GetCurrentNamespace(), GetLineAt(offset + nameGroup.Index));
            type.Attributes = attributes;
            type.Modifiers = new HashSet<string>(HeaderParser.SplitTokens(header.Substring(0, match.Index)));
            type.Parent = GetCurrentType();
            ReadBases(type, header.Substring(match.Index + match.Length));
            _model.Types.Add(type);
            return type;
        }

        private void ReadTopLevelStatement(string raw, int rawStart)
        {
            string header = HeaderParser.StripAttributes(raw, out string attributes, out int start);
            Match match = NamespaceRegex.Match(header);

            if (match.Success)
            {
                _fileNamespace = match.Groups[1].Value;
                _model.Namespaces.Add(new NamespaceModel(_fileNamespace, GetLineAt(rawStart + start), -1));
                return;
            }

            TryReadType(header, attributes, rawStart + start);
        }

        private void ReadMemberStatement(TypeModel owner, string raw, int rawStart)
        {
            string header = HeaderParser.StripAttributes(raw, out string attributes, out int start);
            int offset = rawStart + start;

            if (header.Length == 0 || header[0] == '=')
                return;

            if (TryReadType(header, attributes, offset) != null)
                return;

            List<string> tokens = HeaderParser.SplitTokens(header);
            List<string> leading = tokens.GetRange(0, CountLeadingModifiers(tokens));

            if (leading.Contains("delegate") || leading.Contains("event"))
                return;

            int assign = HeaderParser.FindAssign(header);
            int arrow = HeaderParser.FindArrow(header);
            int paren = HeaderParser.FindTopLevel(header, '(');
            bool isArrowFirst = arrow >= 0 && (assign < 0 || arrow < assign);
            bool isParenFirst = paren >= 0 && (assign < 0 || paren < assign);

            if (isArrowFirst && paren >= 0 && paren < arrow)
            {
                AddMethod(owner, header, attributes, paren, offset, -1);
                return;
            }

            if (isArrowFirst)
            {
                AddProperty(owner, header.Substring(0, arrow), attributes, offset);
                return;
            }

            if (isParenFirst)
            {
                AddMethod(owner, header, attributes, paren, offset, -1);
                return;
            }

            AddFields(owner, header, attributes, offset);
        }

        private void AddMethod(TypeModel owner, string header, string attributes, int paren, int offset, int braceIndex)
        {
            List<string> tokens = HeaderParser.SplitTokens(header.Substring(0, paren));
            int leading = CountLeadingModifiers(tokens);
            int rest = tokens.Count - leading;

            if (rest == 0 || tokens.Contains("operator"))
                return;

            string nameToken = tokens[tokens.Count - 1];
            string fullName = HeaderParser.StripGeneric(nameToken);
            string name = HeaderParser.GetLastSegment(fullName);
            bool isConstructor = rest == 1 && name == owner.Name;

            if (HeaderParser.IsIdentifier(name) == false || name == "this")
                return;

            if (rest == 1 && isConstructor == false)
                return;

            string returnType = string.Join(" ", tokens.GetRange(leading, rest - 1));
            int line = GetLineAt(offset + header.LastIndexOf(nameToken, paren, StringComparison.Ordinal));
            MethodModel method = new MethodModel(name, returnType, line, new HashSet<string>(tokens.GetRange(0, leading)), attributes);
            method.IsConstructor = isConstructor;
            method.IsExplicit = fullName.IndexOf('.') >= 0;
            method.BraceOffset = braceIndex;
            int close = HeaderParser.MatchClose(header, paren);

            if (close > paren)
                ReadParameters(method, header.Substring(paren + 1, close - paren - 1));

            owner.Methods.Add(method);
        }

        private void AddProperty(TypeModel owner, string declaration, string attributes, int offset)
        {
            List<string> tokens = HeaderParser.SplitTokens(declaration.Trim());
            int leading = CountLeadingModifiers(tokens);

            if (tokens.Count - leading < 2)
                return;

            string nameToken = tokens[tokens.Count - 1];
            string name = HeaderParser.GetLastSegment(nameToken);

            if (HeaderParser.IsIdentifier(name) == false || name == "this")
                return;

            string typeName = string.Join(" ", tokens.GetRange(leading, tokens.Count - leading - 1));
            int line = GetLineAt(offset + declaration.LastIndexOf(nameToken, StringComparison.Ordinal));
            PropertyModel property = new PropertyModel(name, typeName, line, new HashSet<string>(tokens.GetRange(0, leading)), attributes);
            property.IsExplicit = nameToken.IndexOf('.') >= 0;
            owner.Properties.Add(property);
        }

        private void AddFields(TypeModel owner, string header, string attributes, int offset)
        {
            List<string> parts = HeaderParser.SplitTopLevel(header, ',');
            string first = HeaderParser.CutAtAssign(parts[0]).TrimEnd();
            List<string> tokens = HeaderParser.SplitTokens(first);
            int leading = CountLeadingModifiers(tokens);

            if (tokens.Count - leading < 2)
                return;

            HashSet<string> modifiers = new HashSet<string>(tokens.GetRange(0, leading));
            string typeName = string.Join(" ", tokens.GetRange(leading, tokens.Count - leading - 1));
            string firstName = tokens[tokens.Count - 1];
            int line = GetLineAt(offset + first.LastIndexOf(firstName, StringComparison.Ordinal));
            AddField(owner, firstName, typeName, line, modifiers, attributes);

            for (int i = 1; i < parts.Count; i++)
            {
                AddField(owner, HeaderParser.CutAtAssign(parts[i]).Trim(), typeName, line, modifiers, attributes);
            }
        }

        private void AddField(TypeModel owner, string name, string typeName, int line, HashSet<string> modifiers, string attributes)
        {
            if (HeaderParser.IsIdentifier(name) == false)
                return;

            owner.Fields.Add(new FieldModel(name, typeName, line, modifiers, attributes));
        }
    }
}
