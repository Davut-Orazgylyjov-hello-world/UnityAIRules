using System;
using System.Collections.Generic;

namespace DayZeroStudio.UnityAIRules.Core
{
    public abstract class MemberModel
    {
        protected MemberModel(string name, int line, HashSet<string> modifiers, string attributes)
        {
            Guard.RequireNotNull(name, nameof(name));
            Guard.RequireNotNull(modifiers, nameof(modifiers));
            Guard.RequireNotNull(attributes, nameof(attributes));

            Name = name;
            Line = line;
            Modifiers = modifiers;
            Attributes = attributes;
        }

        public string Name { get; }

        public int Line { get; }

        public HashSet<string> Modifiers { get; }

        public string Attributes { get; }

        public bool IsStatic
        {
            get { return Modifiers.Contains("static"); }
        }

        public bool IsPublic
        {
            get { return Modifiers.Contains("public"); }
        }

        public bool IsExposed
        {
            get { return Modifiers.Contains("public") || Modifiers.Contains("protected") || Modifiers.Contains("internal"); }
        }

        public bool HasAttribute(string name)
        {
            Guard.RequireNotNull(name, nameof(name));

            return Attributes.IndexOf(name, StringComparison.Ordinal) >= 0;
        }
    }

    public sealed class FieldModel : MemberModel
    {
        public FieldModel(string name, string typeName, int line, HashSet<string> modifiers, string attributes)
            : base(name, line, modifiers, attributes)
        {
            Guard.RequireNotNull(typeName, nameof(typeName));

            TypeName = typeName;
        }

        public string TypeName { get; }

        public bool IsConst
        {
            get { return Modifiers.Contains("const"); }
        }

        public bool IsReadonly
        {
            get { return Modifiers.Contains("readonly"); }
        }

        public bool IsSerializedPrivate
        {
            get { return IsExposed == false && (HasAttribute("SerializeField") || HasAttribute("SerializeReference")); }
        }

        public bool IsInspectorVisible
        {
            get
            {
                if (IsConst || IsStatic || IsReadonly)
                    return false;

                if (HasAttribute("HideInInspector") || HasAttribute("NonSerialized"))
                    return false;

                return IsPublic || HasAttribute("SerializeField");
            }
        }
    }

    public sealed class ParameterModel
    {
        public ParameterModel(string name, string typeName)
        {
            Guard.RequireNotNull(name, nameof(name));
            Guard.RequireNotNull(typeName, nameof(typeName));

            Name = name;
            TypeName = typeName;
        }

        public string Name { get; }

        public string TypeName { get; }
    }

    public sealed class MethodModel : MemberModel
    {
        public MethodModel(string name, string returnType, int line, HashSet<string> modifiers, string attributes)
            : base(name, line, modifiers, attributes)
        {
            Guard.RequireNotNull(returnType, nameof(returnType));

            ReturnType = returnType;
            Parameters = new List<ParameterModel>();
            BraceOffset = -1;
        }

        public string ReturnType { get; }

        public List<ParameterModel> Parameters { get; }

        public bool IsConstructor { get; set; }

        public bool IsExplicit { get; set; }

        public int BraceOffset { get; set; }

        public bool IsNameFixed
        {
            get { return IsConstructor || IsExplicit || IsOverrideOrExtern; }
        }

        private bool IsOverrideOrExtern
        {
            get { return Modifiers.Contains("override") || Modifiers.Contains("extern"); }
        }
    }

    public sealed class PropertyModel : MemberModel
    {
        public PropertyModel(string name, string typeName, int line, HashSet<string> modifiers, string attributes)
            : base(name, line, modifiers, attributes)
        {
            Guard.RequireNotNull(typeName, nameof(typeName));

            TypeName = typeName;
        }

        public string TypeName { get; }

        public bool IsExplicit { get; set; }
    }

    public sealed class TypeModel
    {
        public TypeModel(string name, string kind, string namespaceName, int line)
        {
            Guard.RequireNotNull(name, nameof(name));
            Guard.RequireNotNull(kind, nameof(kind));
            Guard.RequireNotNull(namespaceName, nameof(namespaceName));

            Name = name;
            Kind = kind;
            Namespace = namespaceName;
            Line = line;
            Attributes = string.Empty;
            Modifiers = new HashSet<string>();
            Bases = new List<string>();
            Fields = new List<FieldModel>();
            Methods = new List<MethodModel>();
            Properties = new List<PropertyModel>();
            BodyStart = -1;
            BodyEnd = -1;
        }

        public string Name { get; }

        public string Kind { get; }

        public string Namespace { get; }

        public int Line { get; }

        public string Attributes { get; set; }

        public HashSet<string> Modifiers { get; set; }

        public List<string> Bases { get; }

        public List<FieldModel> Fields { get; }

        public List<MethodModel> Methods { get; }

        public List<PropertyModel> Properties { get; }

        public TypeModel Parent { get; set; }

        public int BodyStart { get; set; }

        public int BodyEnd { get; set; }

        public bool IsInterface
        {
            get { return Kind == "interface"; }
        }

        public bool HasBase(string name)
        {
            Guard.RequireNotNull(name, nameof(name));

            return Bases.Contains(name);
        }

        public bool HasAttribute(string name)
        {
            Guard.RequireNotNull(name, nameof(name));

            return Attributes.IndexOf(name, StringComparison.Ordinal) >= 0;
        }
    }

    public sealed class NamespaceModel
    {
        public NamespaceModel(string name, int line, int braceOffset)
        {
            Guard.RequireNotNull(name, nameof(name));

            Name = name;
            Line = line;
            BraceOffset = braceOffset;
        }

        public string Name { get; }

        public int Line { get; }

        public int BraceOffset { get; }
    }

    public sealed class FileModel
    {
        public List<TypeModel> Types { get; } = new List<TypeModel>();

        public List<NamespaceModel> Namespaces { get; } = new List<NamespaceModel>();
    }
}
