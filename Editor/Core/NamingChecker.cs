using System.Collections.Generic;

namespace DayZeroStudio.UnityAIRules.Core
{
    internal sealed class NamingChecker
    {
        private static readonly HashSet<string> ExternalContractNames = new HashSet<string>
        {
            "callbackOrder",
        };

        private readonly string _path;
        private readonly RulesConfig _config;
        private readonly List<Violation> _violations;

        public NamingChecker(string path, RulesConfig config, List<Violation> violations)
        {
            _path = path;
            _config = config;
            _violations = violations;
        }

        public void Check(FileModel model)
        {
            foreach (NamespaceModel item in model.Namespaces)
            {
                CheckNamespace(item);
            }

            bool isNamespaceReported = false;

            foreach (TypeModel type in model.Types)
            {
                CheckType(type);

                if (isNamespaceReported || IsOutsideNamespace(type) == false)
                    continue;

                AddError(type.Line, "N021", "type '" + type.Name + "' is outside a namespace");
                isNamespaceReported = true;
            }
        }

        private static string BuildSerializedHint(FieldModel field)
        {
            return field.IsInspectorVisible ? " (keep data: [FormerlySerializedAs(\"" + field.Name + "\")])" : string.Empty;
        }

        private bool IsOutsideNamespace(TypeModel type)
        {
            return _config.RequireNamespace && type.Parent == null && type.Namespace.Length == 0;
        }

        private void CheckNamespace(NamespaceModel item)
        {
            foreach (string segment in item.Name.Split('.'))
            {
                if (NameStyle.IsPascal(segment))
                    continue;

                AddError(item.Line, "N020", "namespace segment '" + segment + "' must be PascalCase -> '" + NameStyle.ConvertToPascal(segment) + "'");
            }
        }

        private void CheckType(TypeModel type)
        {
            if (NameStyle.IsPascal(type.Name) == false)
            {
                AddError(type.Line, "N001", type.Kind + " '" + type.Name + "' must be PascalCase -> '" + NameStyle.ConvertToPascal(type.Name) + "'");
            }

            if (type.IsInterface && NameStyle.IsInterfaceName(type.Name) == false)
            {
                AddError(type.Line, "N002", "interface '" + type.Name + "' must start with 'I' -> 'I" + NameStyle.ConvertToPascal(type.Name) + "'");
            }

            foreach (MethodModel method in type.Methods)
            {
                CheckMethod(method);
            }

            foreach (PropertyModel property in type.Properties)
            {
                CheckProperty(property);
            }

            if (type.IsInterface)
                return;

            foreach (FieldModel field in type.Fields)
            {
                CheckField(field);
            }
        }

        private void CheckMethod(MethodModel method)
        {
            foreach (ParameterModel parameter in method.Parameters)
            {
                CheckParameter(parameter, method.Line);
            }

            if (method.IsNameFixed)
                return;

            if (NameStyle.IsPascal(method.Name) == false)
            {
                AddError(method.Line, "N003", "method '" + method.Name + "' must be PascalCase -> '" + NameStyle.ConvertToPascal(method.Name) + "'");
                return;
            }

            if (method.ReturnType == "bool" && NameStyle.IsQuestion(method.Name) == false)
            {
                AddWarning(method.Line, "N006", "bool method '" + method.Name + "' should read as a question (Is/Has/Can...)");
            }
        }

        private void CheckParameter(ParameterModel parameter, int line)
        {
            string name = parameter.Name.TrimStart('@');

            if (NameStyle.IsCamel(name) || name.Trim('_').Length == 0)
                return;

            AddError(line, "N004", "parameter '" + parameter.Name + "' must be camelCase -> '" + NameStyle.ConvertToCamel(name) + "'");
        }

        private void CheckProperty(PropertyModel property)
        {
            bool isFixedName = property.IsExplicit || property.Modifiers.Contains("override") || ExternalContractNames.Contains(property.Name);

            if (isFixedName || NameStyle.IsPascal(property.Name))
                return;

            AddError(property.Line, "N005", "property '" + property.Name + "' must be PascalCase -> '" + NameStyle.ConvertToPascal(property.Name) + "'");
        }

        private void CheckField(FieldModel field)
        {
            if (field.IsConst || field.IsStatic)
            {
                RequirePascal(field, "N010", "const/static field");
                return;
            }

            if (field.IsReadonly && field.IsExposed)
            {
                RequirePascal(field, "N011", "public/protected readonly field");
                return;
            }

            if (field.IsExposed)
            {
                RequireCamel(field, "N013", "public/protected field");
                return;
            }

            if (field.IsSerializedPrivate)
            {
                CheckSerializedPrivate(field);
                return;
            }

            RequireUnderscoreCamel(field, "N012", "private field");
        }

        private void CheckSerializedPrivate(FieldModel field)
        {
            string style = _config.SerializedPrivateFieldStyle;

            if (style == "_camelCase")
            {
                RequireUnderscoreCamel(field, "N014", "[SerializeField] private field");
                return;
            }

            if (style == "camelCase")
                RequireCamel(field, "N014", "[SerializeField] private field");
        }

        private void RequirePascal(FieldModel field, string rule, string kind)
        {
            if (NameStyle.IsPascal(field.Name))
                return;

            AddError(field.Line, rule, kind + " '" + field.Name + "' must be PascalCase -> '" + NameStyle.ConvertToPascal(field.Name) + "'");
        }

        private void RequireCamel(FieldModel field, string rule, string kind)
        {
            if (NameStyle.IsCamel(field.Name))
                return;

            string message = kind + " '" + field.Name + "' must be camelCase -> '" + NameStyle.ConvertToCamel(field.Name) + "'";
            AddError(field.Line, rule, message + BuildSerializedHint(field));
        }

        private void RequireUnderscoreCamel(FieldModel field, string rule, string kind)
        {
            if (NameStyle.IsUnderscoreCamel(field.Name))
                return;

            string message = kind + " '" + field.Name + "' must be _camelCase -> '" + NameStyle.ConvertToUnderscoreCamel(field.Name) + "'";
            AddError(field.Line, rule, message + BuildSerializedHint(field));
        }

        private void AddError(int line, string rule, string message)
        {
            _violations.Add(new Violation(_path, line, rule, Severity.Error, message));
        }

        private void AddWarning(int line, string rule, string message)
        {
            _violations.Add(new Violation(_path, line, rule, Severity.Warning, message));
        }
    }
}
