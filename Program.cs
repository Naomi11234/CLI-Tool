using System;
using System.Collections.Generic;
using System.CommandLine;
using System.IO;
using System.Linq;
using System.Text;

var languageOption = new Option<string[]>("--language", "-l")
{
    Description = "Languages to include, such as cs py, or all.",
    Required = true,
    Arity = ArgumentArity.OneOrMore,
    AllowMultipleArgumentsPerToken = true
};

var outputOption = new Option<string>("--output", "-o")
{
    Description = "Output file name or full path. Default: bundle.txt."
};

var noteOption = new Option<bool>("--note", "-n")
{
    Description = "Add the relative path before each source file."
};

var sortOption = new Option<string>("--sort", "-s")
{
    Description = "Sort by name or type. Default: name."
};

var removeEmptyLinesOption = new Option<bool>("--remove-empty-lines", "-r")
{
    Description = "Remove blank and whitespace-only lines from source files."
};

var authorOption = new Option<string>("--author", "-a")
{
    Description = "Add the author's name at the top of the bundle."
};

var extensionsByLanguage = new Dictionary<string, string[]>(
    StringComparer.OrdinalIgnoreCase)
{
    ["cs"] = new[] { ".cs" },
    ["csharp"] = new[] { ".cs" },
    ["py"] = new[] { ".py" },
    ["python"] = new[] { ".py" },
    ["js"] = new[] { ".js", ".jsx", ".mjs", ".cjs" },
    ["javascript"] = new[] { ".js", ".jsx", ".mjs", ".cjs" },
    ["ts"] = new[] { ".ts", ".tsx" },
    ["typescript"] = new[] { ".ts", ".tsx" },
    ["java"] = new[] { ".java" },
    ["c"] = new[] { ".c", ".h" },
    ["cpp"] = new[] { ".cpp", ".cc", ".cxx", ".h", ".hpp" },
    ["html"] = new[] { ".html", ".htm" },
    ["css"] = new[] { ".css" },
    ["sql"] = new[] { ".sql" },
    ["sh"] = new[] { ".sh" },
    ["ps1"] = new[] { ".ps1" }
};

var bundleCommand = new Command("bundle", "Bundle source files into one file.");
bundleCommand.Options.Add(languageOption);
bundleCommand.Options.Add(outputOption);
bundleCommand.Options.Add(noteOption);
bundleCommand.Options.Add(sortOption);
bundleCommand.Options.Add(removeEmptyLinesOption);
bundleCommand.Options.Add(authorOption);

bundleCommand.SetAction(result =>
{
    var languages = result.GetValue(languageOption) ?? Array.Empty<string>();
    var output = result.GetValue(outputOption) ?? "bundle.txt";
    var sort = result.GetValue(sortOption)?.Trim().ToLowerInvariant() ?? "name";
    var author = result.GetValue(authorOption);
    var addNotes = result.GetValue(noteOption);
    var removeEmptyLines = result.GetValue(removeEmptyLinesOption);

    var languageError = ValidateLanguages(languages);
    if (languageError != null)
        return Fail(languageError);

    if (sort != "name" && sort != "type")
        return Fail("--sort must be name or type.");

    if (string.IsNullOrWhiteSpace(output))
        return Fail("--output must contain a file name.");

    var extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (var language in languages)
    {
        if (language.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var supportedExtensions in extensionsByLanguage.Values)
                extensions.UnionWith(supportedExtensions);
        }
        else
        {
            extensions.UnionWith(extensionsByLanguage[language]);
        }
    }

    try
    {
        var sourceFolder = Directory.GetCurrentDirectory();
        var outputPath = Path.GetFullPath(output, sourceFolder);

        var files = FindSourceFiles(sourceFolder, extensions)
            .OrderBy(file => Path.GetFileName(file), StringComparer.OrdinalIgnoreCase)
            .ThenBy(file => file, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (files.Count == 0)
            return Fail("No matching source files were found.");

        if (sort == "type")
        {
            files = files.OrderBy(
                file => Path.GetExtension(file),
                StringComparer.OrdinalIgnoreCase).ToList();
        }

        var bundle = new StringBuilder();

        if (!string.IsNullOrWhiteSpace(author))
            bundle.AppendLine($"// Author: {author.Trim()}");

        foreach (var file in files)
        {
            if (addNotes)
                bundle.AppendLine($"// Source: {Path.GetRelativePath(sourceFolder, file)}");

            foreach (var line in File.ReadLines(file))
            {
                if (!removeEmptyLines || !string.IsNullOrWhiteSpace(line))
                    bundle.AppendLine(line);
            }

            bundle.AppendLine();
        }

        WriteNewFile(outputPath, bundle.ToString());
        Console.WriteLine($"Bundle saved to: {outputPath}");
        return 0;
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
    {
        return Fail($"Could not create the bundle: {ex.Message}");
    }
});

var createRspCommand = new Command("create-rsp", "Create a response file for bundle.");

createRspCommand.SetAction(_ =>
{
    try
    {
        var languages = Ask("Languages separated by spaces, or all")
            .Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);

        var languageError = ValidateLanguages(languages);
        if (languageError != null)
            return Fail(languageError);

        var output = Ask("Output file [bundle.txt]");
        var addNotes = AskYesNo("Add source paths? (y/n) [n]");
        var sort = Ask("Sort by name or type [name]").ToLowerInvariant();
        var removeEmptyLines = AskYesNo("Remove empty lines? (y/n) [n]");
        var author = Ask("Author name [optional]");
        var rspName = Ask("Response file name [bundle.rsp]");

        if (sort != "" && sort != "name" && sort != "type")
            return Fail("Sort must be name or type.");

        var rspLines = new List<string> { "bundle", "--language" };
        rspLines.AddRange(languages);

        if (output != "")
            rspLines.Add(QuoteRspToken($"--output={output}"));
        if (addNotes)
            rspLines.Add("--note");
        if (sort != "")
            rspLines.Add($"--sort={sort}");
        if (removeEmptyLines)
            rspLines.Add("--remove-empty-lines");
        if (author != "")
            rspLines.Add(QuoteRspToken($"--author={author}"));

        var rspPath = Path.GetFullPath(rspName == "" ? "bundle.rsp" : rspName);
        WriteNewFile(rspPath, string.Join(Environment.NewLine, rspLines));
        Console.WriteLine($"Response file saved to: {rspPath}");
        return 0;
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
        or ArgumentException or OperationCanceledException)
    {
        return Fail($"Could not create the response file: {ex.Message}");
    }
});

var rootCommand = new RootCommand("File Bundler CLI");
rootCommand.Subcommands.Add(bundleCommand);
rootCommand.Subcommands.Add(createRspCommand);

return rootCommand.Parse(args).Invoke();

string? ValidateLanguages(string[] languages)
{
    if (languages.Length == 0)
        return "Enter at least one language, or use all.";

    foreach (var language in languages)
    {
        if (!language.Equals("all", StringComparison.OrdinalIgnoreCase) &&
            !extensionsByLanguage.ContainsKey(language))
        {
            return $"Unsupported language: {language}";
        }
    }

    return null;
}

static IEnumerable<string> FindSourceFiles(string root, HashSet<string> extensions)
{
    var excludedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", "debug", "release", "publish", ".git", ".vs", "node_modules"
    };

    var folders = new Stack<string>();
    folders.Push(root);

    while (folders.Count > 0)
    {
        var folder = folders.Pop();

        foreach (var file in Directory.EnumerateFiles(folder))
        {
            if (extensions.Contains(Path.GetExtension(file)) &&
                (File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0)
            {
                yield return file;
            }
        }

        foreach (var child in Directory.EnumerateDirectories(folder))
        {
            if (!excludedFolders.Contains(Path.GetFileName(child)) &&
                (File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0)
            {
                folders.Push(child);
            }
        }
    }
}

static void WriteNewFile(string path, string text)
{
    using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
    using var writer = new StreamWriter(stream);
    writer.Write(text);
}

static string Ask(string question)
{
    Console.Write($"{question}: ");
    var answer = Console.ReadLine();

    if (answer == null)
        throw new OperationCanceledException("Input ended.");

    return answer.Trim();
}

static bool AskYesNo(string question)
{
    while (true)
    {
        var answer = Ask(question).ToLowerInvariant();

        if (answer == "y" || answer == "yes")
            return true;

        if (answer == "" || answer == "n" || answer == "no")
            return false;

        Console.WriteLine("Please enter y or n.");
    }
}

static string QuoteRspToken(string token)
{
    if (token.Contains('"') || token.Contains('#'))
        throw new ArgumentException("Response file values cannot contain a double quote or #.");

    return $"\"{token}\"";
}

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}