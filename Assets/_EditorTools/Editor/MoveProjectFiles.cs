using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;

/// <summary>
/// Puts the generated Core and RoadGraph projects inside their own folders, so Visual Studio shows
/// Tools, Geom... at the top of the project instead of Assets/_Core/Tools.
/// Unity still writes its own copies in the root folder; the solution just doesn't use them.
/// To undo: delete this file, regenerate project files and delete the .csproj files in those folders.
/// </summary>
public class MoveProjectFiles : AssetPostprocessor
{
    private const string ToRoot = @"..\..\";

    private static readonly Dictionary<string, string> ProjectFolders = new()
    {
        { "Core.csproj", @"Assets\_Core\" },
        { "RoadGraph.csproj", @"Assets\_RoadGraph\" },
    };

    // Called by the Visual Studio package for every project it generates
    private static string OnGeneratedCSProject(string path, string content)
    {
        XDocument project = XDocument.Parse(content, LoadOptions.PreserveWhitespace);
        foreach (XElement reference in project.Descendants("ProjectReference"))
        {
            XAttribute include = reference.Attribute("Include");
            if (ProjectFolders.TryGetValue(include.Value, out string referenceFolder))
                include.Value = referenceFolder + include.Value;
        }
        content = project.ToString(SaveOptions.DisableFormatting);

        string fileName = Path.GetFileName(path);
        if (ProjectFolders.TryGetValue(fileName, out string folder) && Directory.Exists(folder))
        {
            MakeRelativeTo(project, folder);
            WriteIfChanged(folder + fileName, project.ToString(SaveOptions.DisableFormatting));
        }
        return content;
    }

    private static string OnGeneratedSlnSolution(string path, string content)
    {
        if (Path.GetExtension(path) != ".slnx")
            return content;

        XDocument solution = XDocument.Parse(content);
        HashSet<string> added = new(StringComparer.OrdinalIgnoreCase);
        foreach (XElement project in solution.Descendants("Project").ToList())
        {
            XAttribute projectPath = project.Attribute("Path");
            if (ProjectFolders.TryGetValue(projectPath.Value, out string folder))
                projectPath.Value = (folder + projectPath.Value).Replace('\\', '/');
            if (!added.Add(projectPath.Value))
                project.Remove();
        }
        return solution.ToString();
    }

    private static void MakeRelativeTo(XDocument project, string folder)
    {
        foreach (XElement element in project.Descendants())
        {
            if (element.Name == "BaseIntermediateOutputPath" || element.Name == "OutputPath" || element.Name == "HintPath")
                element.Value = Relative(element.Value, folder);
            else if (element.Name == "BaseDirectory")
                element.Value = ToRoot;

            // Names like <Reference Include="Unity.Entities"> aren't paths
            XAttribute include = element.Attribute("Include");
            if (include != null && File.Exists(include.Value))
                include.Value = Relative(include.Value, folder);
        }
    }

    private static string Relative(string path, string folder)
    {
        if (Path.IsPathRooted(path))
            return path;
        return path.StartsWith(folder) ? path.Substring(folder.Length) : ToRoot + path;
    }

    private static void WriteIfChanged(string path, string content)
    {
        if (!File.Exists(path) || File.ReadAllText(path) != content)
            File.WriteAllText(path, content);
    }
}
