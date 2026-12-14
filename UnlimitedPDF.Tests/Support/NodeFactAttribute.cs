using System.Diagnostics;

namespace UnlimitedPDF.Tests.Support;

/// <summary>
/// A fact that runs the demo's own JavaScript under Node, so it runs only where <c>node</c> is on the path; otherwise
/// it is reported as skipped, with the reason.
/// </summary>
public sealed class NodeFactAttribute : FactAttribute
{
    #region Constructors and Finalizers

    public NodeFactAttribute()
    {
        if (!NodeScript.IsAvailable) Skip = "Node is not installed: install Node.js to run the demo's JavaScript checks.";
    }

    #endregion
}

/// <summary>
/// Runs a JavaScript module under Node with input on standard input, for tests of the demo's browser code.
/// </summary>
internal static class NodeScript
{
    #region Fields and Constants

    private static readonly Lazy<bool> _available = new(() =>
    {
        try
        {
            return Run("console.log('ok');", string.Empty).Trim() == "ok";
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    });

    #endregion

    #region Methods

    #region Public Methods

    /// <summary>
    /// Runs <paramref name="module"/> as an ES module and returns what it writes to standard output.
    /// </summary>
    /// <param name="module">The module's source.</param>
    /// <param name="input">The text sent to its standard input.</param>
    /// <returns>Its standard output.</returns>
    /// <exception cref="InvalidOperationException">The script exits with an error.</exception>
    public static string Run(string module, string input)
    {
        string directory = Path.Combine(Path.GetTempPath(), "unlimitedpdf-node-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "test.mjs");
        try
        {
            File.WriteAllText(path, module);
            var start = new ProcessStartInfo("node", $"\"{path}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var process = Process.Start(start)!;
            process.StandardInput.Write(input);
            process.StandardInput.Close();
            var error = process.StandardError.ReadToEndAsync();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0) throw new InvalidOperationException($"node exited with {process.ExitCode}: {error.Result}");
            return output;
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    #endregion

    #endregion

    #region Properties, Indexers

    /// <summary>
    /// Gets whether <c>node</c> runs here.
    /// </summary>
    public static bool IsAvailable => _available.Value;

    #endregion
}
