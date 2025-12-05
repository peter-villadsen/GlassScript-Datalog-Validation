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
        private readonly string _souffleCommand;
        private readonly string _fileName;
        private readonly string _arguments;
        
        public SouffleEngine() : this("souffle")
        {
        }
        
        public SouffleEngine(string souffleCommand)
        {
            _souffleCommand = souffleCommand;
            
            // Parse command into filename and arguments
            // e.g., "wsl -- souffle" becomes fileName="wsl", arguments="-- souffle"
            var parts = souffleCommand.Trim().Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0)
            {
                _fileName = parts[0];
                _arguments = parts.Length > 1 ? parts[1] : string.Empty;
            }
            else
            {
                _fileName = "souffle";
                _arguments = string.Empty;
            }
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
                return ExecuteFile(tempFile);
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
        
        /// <summary>
        /// Executes a Datalog file that already exists on disk.
        /// </summary>
        public DatalogResults ExecuteFile(string filePath)
        {
            if (!IsAvailable())
            {
                throw new InvalidOperationException(
                    "Soufflé is not installed or not in PATH. " + GetInstallationInstructions());
            }
            
            // Convert Windows path to WSL path if using WSL
            string processedPath = filePath;
            if (_fileName.Equals("wsl", StringComparison.OrdinalIgnoreCase))
            {
                processedPath = ConvertToWslPath(filePath);
            }
            
            // Execute souffle with -D- flag (output to stdout)
            var arguments = string.IsNullOrEmpty(_arguments) 
                ? $"-D- \"{processedPath}\""
                : $"{_arguments} -D- \"{processedPath}\"";
                
            var startInfo = new ProcessStartInfo
            {
                FileName = _fileName,
                Arguments = arguments,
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
        
        /// <summary>
        /// Converts a Windows path to WSL path format.
        /// Example: C:\Users\file.txt -> /mnt/c/Users/file.txt
        /// </summary>
        private static string ConvertToWslPath(string windowsPath)
        {
            if (string.IsNullOrEmpty(windowsPath))
                return windowsPath;
                
            // Get full path
            string fullPath = Path.GetFullPath(windowsPath);
            
            // Convert backslashes to forward slashes
            string unixPath = fullPath.Replace('\\', '/');
            
            // Convert drive letter (C:) to /mnt/c format
            if (unixPath.Length >= 2 && unixPath[1] == ':')
            {
                char driveLetter = char.ToLower(unixPath[0]);
                unixPath = $"/mnt/{driveLetter}{unixPath.Substring(2)}";
            }
            
            return unixPath;
        }
        
        public bool IsAvailable()
        {
            try
            {
                var arguments = string.IsNullOrEmpty(_arguments)
                    ? "--version"
                    : $"{_arguments} --version";
                    
                var startInfo = new ProcessStartInfo
                {
                    FileName = _fileName,
                    Arguments = arguments,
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

3. Verify installation: souffle --version";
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
