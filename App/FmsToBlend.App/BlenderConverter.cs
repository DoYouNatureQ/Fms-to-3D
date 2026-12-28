using System.Diagnostics;
using System.IO;

namespace FmsToBlend.App;

public static class BlenderConverter
{
    public static string? FindBlender()
    {
        string? env = Environment.GetEnvironmentVariable("BLENDER_EXE");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env))
        {
            return env;
        }

        string[] roots =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        ];

        foreach (string root in roots)
        {
            string dir = Path.Combine(root, "Blender Foundation");
            if (!Directory.Exists(dir))
            {
                continue;
            }

            foreach (string sub in Directory.EnumerateDirectories(dir, "Blender *").OrderByDescending(x => x))
            {
                string exe = Path.Combine(sub, "blender.exe");
                if (File.Exists(exe))
                {
                    return exe;
                }
            }
        }

        string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (string part in pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string exe = Path.Combine(part.Trim(), "blender.exe");
            if (File.Exists(exe))
            {
                return exe;
            }
        }

        return null;
    }

    public static bool Convert(string blenderExe, string glbPath, string blendPath, out string error)
    {
        error = string.Empty;
        string script = Path.Combine(Path.GetTempPath(), $"fms2blend_{Guid.NewGuid():N}.py");
        File.WriteAllText(script,
            "import bpy, sys\n" +
            "args = sys.argv[sys.argv.index('--') + 1:]\n" +
            "bpy.ops.wm.read_factory_settings(use_empty=True)\n" +
            "bpy.ops.import_scene.gltf(filepath=args[0])\n" +
            "bpy.ops.wm.save_as_mainfile(filepath=args[1])\n");

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = blenderExe,
                Arguments = $"--background --python \"{script}\" -- \"{glbPath}\" \"{blendPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using Process process = Process.Start(psi) ?? throw new InvalidOperationException("Unable to start Blender.");
            Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
            Task<string> stderrTask = process.StandardError.ReadToEndAsync();
            Task.WaitAll(stdoutTask, stderrTask);
            process.WaitForExit();

            if (process.ExitCode != 0 || !File.Exists(blendPath))
            {
                error = string.IsNullOrWhiteSpace(stderrTask.Result) ? stdoutTask.Result : stderrTask.Result;
                return false;
            }

            return true;
        }
        finally
        {
            if (File.Exists(script))
            {
                File.Delete(script);
            }
        }
    }
}
