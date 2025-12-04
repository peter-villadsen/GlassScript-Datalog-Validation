using System;
using System.Diagnostics;
using System.IO;

namespace GlassScript.Language.Analysis
{
    /// <summary>
    /// Soufflé engine implementation (requires external Soufflé installation).
    /// Executes Soufflé as an external process.
    /// </summary>
    public class SouffleEngine : IDatalogEngine
    {
        private readonly string _soufflePath;
        
        public DatalogDialect Dialect => DatalogDialect.Souffle;
        
        public SouffleEngine() : this("souffle")
        {
        }
        
        public SouffleEngine(string soufflePath)
        {
            _soufflePath = soufflePath;
        }
        
        public DatalogResults Execute(string program)
        {
            if (!IsAvailable())
            {
                throw new InvalidOperationException(
                    "Soufflé is not installed or not in PATH. " + GetInstallationInstructions());
            }
            
            // Write program to temp file
            var tempFile = Path.GetTempFileName() + ".dl";
            File.WriteAllText(tempFile, program);
            
            try
            {
                // Execute souffle with -D- flag (output to stdout)
                var startInfo = new ProcessStartInfo
                {
                    FileName = _soufflePath,
                    Arguments = $"-D- \"{tempFile}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                
                using (var process = Process.Start(startInfo)!)
                {
                    var output = process.StandardOutput.ReadToEnd();
                    var error = process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    
                    if (process.ExitCode != 0)
                    {
                        throw new InvalidOperationException(
                            $"Soufflé execution failed with exit code {process.ExitCode}:\n{error}");
                    }
                    
                    return ParseSouffleOutput(output);
                }
            }
            finally
            {
                // Clean up temp file
                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }
            }
        }
        
        public bool IsAvailable()
        {
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = _soufflePath,
                    Arguments = "--version",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                
                using (var process = Process.Start(startInfo)!)
                {
                    process.WaitForExit();
                    return process.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }
        
        public string GetInstallationInstructions()
        {
            return @"To use Soufflé:

1. Install Soufflé from https://souffle-lang.github.io/install

   Windows (via WSL):
   - Install WSL: wsl --install
   - In WSL: sudo apt-get install souffle

   macOS:
   - brew install souffle

   Linux:
   - sudo apt-get install souffle  (Ubuntu/Debian)
   - sudo dnf install souffle      (Fedora)

2. Ensure 'souffle' is in your PATH

3. Verify installation: souffle --version

Note: Soufflé provides advanced features and optimizations, but requires
external installation. For a pure C# solution, consider using Sharpalog instead.";
        }
        
        private DatalogResults ParseSouffleOutput(string output)
        {
            var results = new DatalogResults();
            
            // Parse Soufflé output format
            // Format: relationName(arg1, arg2, ...)
            // Or with -D- flag: lines of tab-separated values
            
            var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            string? currentRelation = null;
            
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("//"))
                    continue;
                
                // Check if this is a relation header (format: ---------------\nrelationName\n---------------)
                if (line.StartsWith("---"))
                    continue;
                
                // If line doesn't contain tabs, it's likely a relation name
                if (!line.Contains("\t"))
                {
                    currentRelation = line.Trim();
                    continue;
                }
                
                // Parse tuple
                if (currentRelation != null)
                {
                    var values = line.Split('\t');
                    results.AddTuple(currentRelation, values);
                }
            }
            
            return results;
        }
    }
}
