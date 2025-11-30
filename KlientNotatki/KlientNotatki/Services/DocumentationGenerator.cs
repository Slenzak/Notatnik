using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace KlientNotatki.Services
{
    internal static class DocumentationGenerator
    {
        public static string GenerateDocumentation(string projectPath)
        {
            var classes = new List<ClassInfo>();
            
            var allowedDirectories = new[] { "Services", "ViewModels", "Models", "Views" };
            var allowedRootFiles = new[] { "App.xaml.cs", "AppShell.xaml.cs", "MauiProgram.cs" };
            
            var files = new List<string>();
            foreach (var dir in allowedDirectories)
            {
                var dirPath = Path.Combine(projectPath, dir);
                if (Directory.Exists(dirPath))
                {
                    files.AddRange(Directory.GetFiles(dirPath, "*.cs", SearchOption.TopDirectoryOnly));
                }
            }
            foreach (var fileName in allowedRootFiles)
            {
                var filePath = Path.Combine(projectPath, fileName);
                if (File.Exists(filePath))
                {
                    files.Add(filePath);
                }
            }
            files = files
                .Where(f => 
                    !f.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase) &&
                    !f.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase) &&
                    !f.Contains("\\obj\\") &&
                    !f.Contains("\\bin\\") &&
                    !f.Contains("\\Platforms\\"))
                .ToList();

            foreach (var file in files)
            {
                try
                {
                    string content = File.ReadAllText(file);
                    var classInfo = ParseFile(content, file);
                    if (classInfo != null)
                    {
                        classes.Add(classInfo);
                    }
                }
                catch { }
            }

            return GenerateHtml(classes);
        }

        private static ClassInfo? ParseFile(string content, string filePath)
        {
            var classInfo = new ClassInfo
            {
                FilePath = Path.GetFileName(filePath)
            };
            var namespaceMatch = Regex.Match(content, @"namespace\s+([^\s{]+)");
            if (namespaceMatch.Success)
            {
                classInfo.Namespace = namespaceMatch.Groups[1].Value;
            }
            var classMatch = Regex.Match(content, @"(public|internal|private)?\s*(static)?\s*(abstract)?\s*class\s+(\w+)(?:\s*:\s*([^{]+))?");
            if (classMatch.Success)
            {
                classInfo.AccessModifier = classMatch.Groups[1].Value;
                classInfo.IsStatic = !string.IsNullOrEmpty(classMatch.Groups[2].Value);
                classInfo.IsAbstract = !string.IsNullOrEmpty(classMatch.Groups[3].Value);
                classInfo.Name = classMatch.Groups[4].Value;
                classInfo.BaseClass = classMatch.Groups[5].Value?.Trim();
            }
            else
            {
                return null;
            }
            var methodPattern = @"(public|private|internal|protected)?\s*(static)?\s*(async)?\s*(virtual|override|abstract)?\s*(Task(?:<[^>]+>)?|\w+\??)\s+(\w+)\s*\(([^)]*)\)";
            var methodMatches = Regex.Matches(content, methodPattern);
            foreach (Match match in methodMatches)
            {
                int methodStart = match.Index;
                string methodName = match.Groups[6].Value;
                int bodyStart = content.IndexOf('{', match.Index + match.Length);
                if (bodyStart != -1)
                {
                    int braceCount = 0;
                    int bodyEnd = bodyStart;
                    bool found = false;
                    for (int i = bodyStart; i < Math.Min(content.Length, bodyStart + 500); i++)
                    {
                        if (content[i] == '{') braceCount++;
                        if (content[i] == '}') braceCount--;
                        if (braceCount == 0 && i > bodyStart)
                        {
                            bodyEnd = i;
                            found = true;
                            break;
                        }
                    }
                    
                    if (found)
                    {
                        string methodBody = content.Substring(bodyStart + 1, bodyEnd - bodyStart - 1).Trim();
                        if (IsSimpleIfMethod(methodBody))
                        {
                            continue;
                        }
                    }
                }
                
                var method = new MethodInfo
                {
                    AccessModifier = match.Groups[1].Value,
                    IsStatic = !string.IsNullOrEmpty(match.Groups[2].Value),
                    IsAsync = !string.IsNullOrEmpty(match.Groups[3].Value),
                    IsVirtual = match.Groups[4].Value == "virtual",
                    IsOverride = match.Groups[4].Value == "override",
                    IsAbstract = match.Groups[4].Value == "abstract",
                    ReturnType = match.Groups[5].Value,
                    Name = match.Groups[6].Value,
                    Parameters = ParseParameters(match.Groups[7].Value),
                };
                classInfo.Methods.Add(method);
            }
            var propertyPattern = @"(public|private|internal|protected)?\s*(static)?\s*(\w+(?:<[^>]+>)?\??)\s+(\w+)\s*\{[^}]*get[^}]*\}[^;]*;";
            var propertyMatches = Regex.Matches(content, propertyPattern);
            foreach (Match match in propertyMatches)
            {
                
                var property = new PropertyInfo
                {
                    AccessModifier = match.Groups[1].Value,
                    IsStatic = !string.IsNullOrEmpty(match.Groups[2].Value),
                    Type = match.Groups[3].Value,
                    Name = match.Groups[4].Value,
                };
                classInfo.Properties.Add(property);
            }
            var eventPattern = @"(public|private|internal|protected)?\s*event\s+(\w+(?:<[^>]+>)?)\s+(\w+)";
            var eventMatches = Regex.Matches(content, eventPattern);
            foreach (Match match in eventMatches)
            {
                var eventInfo = new EventInfo
                {
                    AccessModifier = match.Groups[1].Value,
                    Type = match.Groups[2].Value,
                    Name = match.Groups[3].Value
                };
                classInfo.Events.Add(eventInfo);
            }

            return classInfo;
        }

        private static List<ParameterInfo> ParseParameters(string parametersString)
        {
            var parameters = new List<ParameterInfo>();
            if (string.IsNullOrWhiteSpace(parametersString))
                return parameters;

            var paramParts = SplitParameters(parametersString);
            foreach (var paramPart in paramParts)
            {
                var trimmed = paramPart.Trim();
                if (string.IsNullOrWhiteSpace(trimmed))
                    continue;
                var paramPattern = @"(\w+(?:<[^>]+>)?\??)\s+(\w+)";
                var match = Regex.Match(trimmed, paramPattern);
                if (match.Success)
                {
                    parameters.Add(new ParameterInfo
                    {
                        Type = match.Groups[1].Value,
                        Name = match.Groups[2].Value
                    });
                }
            }

            return parameters;
        }

        private static List<string> SplitParameters(string parametersString)
        {
            var parts = new List<string>();
            int depth = 0;
            int start = 0;

            for (int i = 0; i < parametersString.Length; i++)
            {
                char c = parametersString[i];
                if (c == '<') depth++;
                else if (c == '>') depth--;
                else if (c == ',' && depth == 0)
                {
                    parts.Add(parametersString.Substring(start, i - start));
                    start = i + 1;
                }
            }

            if (start < parametersString.Length)
            {
                parts.Add(parametersString.Substring(start));
            }

            return parts;
        }
        private static bool IsSimpleIfMethod(string methodBody)
        {
            if (string.IsNullOrWhiteSpace(methodBody))
                return true;
            string cleaned = Regex.Replace(methodBody, @"\s+", " ").Trim();
            if (Regex.IsMatch(cleaned, @"^if\s*\([^)]+\)\s*(return\s+[^;]+;|{\s*return\s+[^;]+;\s*})$", RegexOptions.IgnoreCase))
            {
                return true;
            }
            if (Regex.IsMatch(cleaned, @"^if\s*\([^)]+\)\s*{\s*[^}]{0,100}\s*}$", RegexOptions.IgnoreCase))
            {
                int nonWhitespace = cleaned.Count(c => !char.IsWhiteSpace(c));
                if (nonWhitespace < 50)
                {
                    return true;
                }
            }
            
            return false;
        }

        private static string GenerateHtml(List<ClassInfo> classes)
        {
            var html = new StringBuilder();
            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html lang=\"en\">");
            html.AppendLine("<head>");
            html.AppendLine("    <meta charset=\"UTF-8\">");
            html.AppendLine("    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
            html.AppendLine("    <title>Code Documentation</title>");
            html.AppendLine("    <style>");
            html.AppendLine("        body { font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; margin: 20px; background-color: #f5f5f5; }");
            html.AppendLine("        .container { max-width: 1200px; margin: 0 auto; background-color: white; padding: 30px; border-radius: 8px; box-shadow: 0 2px 4px rgba(0,0,0,0.1); }");
            html.AppendLine("        h1 { color: #2c3e50; border-bottom: 3px solid #3498db; padding-bottom: 10px; }");
            html.AppendLine("        h2 { color: #34495e; margin-top: 30px; border-left: 4px solid #3498db; padding-left: 10px; }");
            html.AppendLine("        h3 { color: #555; margin-top: 20px; }");
            html.AppendLine("        .class-info { background-color: #f8f9fa; padding: 20px; margin: 20px 0; border-radius: 5px; border-left: 4px solid #3498db; }");
            html.AppendLine("        .namespace { color: #7f8c8d; font-style: italic; margin-bottom: 10px; }");
            html.AppendLine("        .class-header { font-size: 1.3em; font-weight: bold; color: #2c3e50; margin-bottom: 15px; }");
            html.AppendLine("        .method, .property, .event { background-color: white; padding: 15px; margin: 10px 0; border-radius: 4px; border: 1px solid #ddd; }");
            html.AppendLine("        .method-name, .property-name, .event-name { font-weight: bold; color: #2980b9; font-size: 1.1em; }");
            html.AppendLine("        .signature { font-family: 'Courier New', monospace; color: #27ae60; background-color: #ecf0f1; padding: 5px 10px; border-radius: 3px; margin: 5px 0; }");
            html.AppendLine("        .access-modifier { color: #e74c3c; font-weight: bold; }");
            html.AppendLine("        .return-type { color: #8e44ad; }");
            html.AppendLine("        .parameter { color: #d35400; }");
            html.AppendLine("        .file-path { color: #95a5a6; font-size: 0.9em; margin-top: 5px; }");
            html.AppendLine("        .badge { display: inline-block; padding: 3px 8px; border-radius: 3px; font-size: 0.8em; margin-left: 5px; }");
            html.AppendLine("        .badge-static { background-color: #3498db; color: white; }");
            html.AppendLine("        .badge-abstract { background-color: #9b59b6; color: white; }");
            html.AppendLine("        .badge-async { background-color: #16a085; color: white; }");
            html.AppendLine("        .badge-override { background-color: #e67e22; color: white; }");
            html.AppendLine("        .badge-virtual { background-color: #f39c12; color: white; }");
            html.AppendLine("        .summary { margin-top: 20px; padding: 15px; background-color: #fff3cd; border-left: 4px solid #ffc107; }");
            html.AppendLine("        .summary h3 { margin-top: 0; }");
            html.AppendLine("        ul { list-style-type: none; padding-left: 0; }");
            html.AppendLine("        li { margin: 5px 0; }");
            html.AppendLine("    </style>");
            html.AppendLine("</head>");
            html.AppendLine("<body>");
            html.AppendLine("    <div class=\"container\">");
            html.AppendLine("        <h1>📚 Code Documentation</h1>");
            html.AppendLine("        <div class=\"summary\">");
            html.AppendLine($"            <h3>Summary</h3>");
            html.AppendLine($"            <p><strong>Total Classes:</strong> {classes.Count}</p>");
            html.AppendLine($"            <p><strong>Total Methods:</strong> {classes.Sum(c => c.Methods.Count)}</p>");
            html.AppendLine($"            <p><strong>Total Properties:</strong> {classes.Sum(c => c.Properties.Count)}</p>");
            html.AppendLine($"            <p><strong>Total Events:</strong> {classes.Sum(c => c.Events.Count)}</p>");
            html.AppendLine($"            <p><strong>Generated:</strong> {DateTime.Now:yyyy-MM-dd HH:mm:ss}</p>");
            html.AppendLine("        </div>");

            foreach (var classInfo in classes.OrderBy(c => c.Namespace).ThenBy(c => c.Name))
            {
                html.AppendLine("        <div class=\"class-info\">");
                html.AppendLine($"            <div class=\"namespace\">📦 Namespace: {classInfo.Namespace}</div>");
                html.AppendLine($"            <div class=\"class-header\">");
                html.Append($"                🏷️ {classInfo.Name}");
                if (classInfo.IsStatic)
                    html.Append(" <span class=\"badge badge-static\">static</span>");
                if (classInfo.IsAbstract)
                    html.Append(" <span class=\"badge badge-abstract\">abstract</span>");
                if (!string.IsNullOrEmpty(classInfo.AccessModifier))
                    html.Append($" <span class=\"access-modifier\">[{classInfo.AccessModifier}]</span>");
                if (!string.IsNullOrEmpty(classInfo.BaseClass))
                    html.Append($" <span style=\"color: #7f8c8d;\">: {classInfo.BaseClass}</span>");
                html.AppendLine();
                html.AppendLine("            </div>");
                html.AppendLine($"            <div class=\"file-path\">📄 File: {classInfo.FilePath}</div>");
                
                if (!string.IsNullOrWhiteSpace(classInfo.Description))
                {
                    html.AppendLine($"            <div style=\"margin: 10px 0; padding: 10px; background-color: #e8f4f8; border-left: 3px solid #3498db; font-style: italic; color: #2c3e50;\">💬 {classInfo.Description}</div>");
                }

                if (classInfo.Methods.Count > 0)
                {
                    html.AppendLine("            <h3>Methods</h3>");
                    foreach (var method in classInfo.Methods.OrderBy(m => m.Name))
                    {
                        html.AppendLine("            <div class=\"method\">");
                        html.Append($"                <div class=\"method-name\">🔧 {method.Name}</div>");
                        html.Append("                <div class=\"signature\">");
                        if (!string.IsNullOrEmpty(method.AccessModifier))
                            html.Append($"<span class=\"access-modifier\">{method.AccessModifier}</span> ");
                        if (method.IsStatic)
                            html.Append("<span class=\"badge badge-static\">static</span> ");
                        if (method.IsAsync)
                            html.Append("<span class=\"badge badge-async\">async</span> ");
                        if (method.IsVirtual)
                            html.Append("<span class=\"badge badge-virtual\">virtual</span> ");
                        if (method.IsOverride)
                            html.Append("<span class=\"badge badge-override\">override</span> ");
                        html.Append($"<span class=\"return-type\">{method.ReturnType}</span> ");
                        html.Append($"{method.Name}(");
                        if (method.Parameters.Count > 0)
                        {
                            html.Append(string.Join(", ", method.Parameters.Select(p => $"<span class=\"parameter\">{p.Type} {p.Name}</span>")));
                        }
                        html.Append(")");
                        html.AppendLine("                </div>");
                        if (!string.IsNullOrWhiteSpace(method.Description))
                        {
                            html.AppendLine($"                <div style=\"margin-top: 8px; padding: 8px; background-color: #f0f8ff; border-left: 2px solid #5dade2; font-size: 0.9em; color: #34495e;\">💬 {method.Description}</div>");
                        }
                        html.AppendLine("            </div>");
                    }
                }

                if (classInfo.Properties.Count > 0)
                {
                    html.AppendLine("            <h3>Properties</h3>");
                    foreach (var property in classInfo.Properties.OrderBy(p => p.Name))
                    {
                        html.AppendLine("            <div class=\"property\">");
                        html.Append($"                <div class=\"property-name\">📋 {property.Name}</div>");
                        html.Append("                <div class=\"signature\">");
                        if (!string.IsNullOrEmpty(property.AccessModifier))
                            html.Append($"<span class=\"access-modifier\">{property.AccessModifier}</span> ");
                        if (property.IsStatic)
                            html.Append("<span class=\"badge badge-static\">static</span> ");
                        html.Append($"<span class=\"return-type\">{property.Type}</span> {property.Name}");
                        html.AppendLine("                </div>");
                        if (!string.IsNullOrWhiteSpace(property.Description))
                        {
                            html.AppendLine($"                <div style=\"margin-top: 8px; padding: 8px; background-color: #f0f8ff; border-left: 2px solid #5dade2; font-size: 0.9em; color: #34495e;\">💬 {property.Description}</div>");
                        }
                        html.AppendLine("            </div>");
                    }
                }

                if (classInfo.Events.Count > 0)
                {
                    html.AppendLine("            <h3>Events</h3>");
                    foreach (var eventInfo in classInfo.Events.OrderBy(e => e.Name))
                    {
                        html.AppendLine("            <div class=\"event\">");
                        html.Append($"                <div class=\"event-name\">⚡ {eventInfo.Name}</div>");
                        html.Append("                <div class=\"signature\">");
                        if (!string.IsNullOrEmpty(eventInfo.AccessModifier))
                            html.Append($"<span class=\"access-modifier\">{eventInfo.AccessModifier}</span> ");
                        html.Append($"event <span class=\"return-type\">{eventInfo.Type}</span> {eventInfo.Name}");
                        html.AppendLine("                </div>");
                        html.AppendLine("            </div>");
                    }
                }

                html.AppendLine("        </div>");
            }

            html.AppendLine("    </div>");
            html.AppendLine("</body>");
            html.AppendLine("</html>");

            return html.ToString();
        }

        private class ClassInfo
        {
            public string Namespace { get; set; } = "";
            public string Name { get; set; } = "";
            public string AccessModifier { get; set; } = "";
            public bool IsStatic { get; set; }
            public bool IsAbstract { get; set; }
            public string BaseClass { get; set; } = "";
            public string FilePath { get; set; } = "";
            public string Description { get; set; } = "";
            public List<MethodInfo> Methods { get; set; } = new();
            public List<PropertyInfo> Properties { get; set; } = new();
            public List<EventInfo> Events { get; set; } = new();
        }

        private class MethodInfo
        {
            public string AccessModifier { get; set; } = "";
            public bool IsStatic { get; set; }
            public bool IsAsync { get; set; }
            public bool IsVirtual { get; set; }
            public bool IsOverride { get; set; }
            public bool IsAbstract { get; set; }
            public string ReturnType { get; set; } = "";
            public string Name { get; set; } = "";
            public List<ParameterInfo> Parameters { get; set; } = new();
            public string Description { get; set; } = "";
        }

        private class PropertyInfo
        {
            public string AccessModifier { get; set; } = "";
            public bool IsStatic { get; set; }
            public string Type { get; set; } = "";
            public string Name { get; set; } = "";
            public string Description { get; set; } = "";
        }

        private class EventInfo
        {
            public string AccessModifier { get; set; } = "";
            public string Type { get; set; } = "";
            public string Name { get; set; } = "";
        }

        private class ParameterInfo
        {
            public string Type { get; set; } = "";
            public string Name { get; set; } = "";
        }
    }
}

