using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Linq;
using System.Text;

// Minimal single-file, per-user Windows Installer. Run from the build directory.
internal static class Pack
{
    const string Lib = "msi.dll";
    [DllImport(Lib, CharSet = CharSet.Unicode)]
    static extern uint MsiOpenDatabase(string path, IntPtr mode, out uint db);
    [DllImport(Lib, CharSet = CharSet.Unicode)]
    static extern uint MsiDatabaseImport(uint db, string folder, string file);
    [DllImport(Lib, CharSet = CharSet.Unicode)]
    static extern uint MsiDatabaseOpenView(uint db, string sql, out uint view);
    [DllImport(Lib, CharSet = CharSet.Unicode)]
    static extern uint MsiGetSummaryInformation(uint db, string path, uint updates, out uint info);
    [DllImport(Lib, CharSet = CharSet.Unicode)]
    static extern uint MsiSummaryInfoSetProperty(uint info, uint id, uint vt, int n, IntPtr time, string text);
    [DllImport(Lib)]
    static extern uint MsiSummaryInfoPersist(uint info);
    [DllImport(Lib)]
    static extern uint MsiCreateRecord(uint fields);
    [DllImport(Lib, CharSet = CharSet.Unicode)]
    static extern uint MsiRecordSetStream(uint o, uint field, string file);
    [DllImport(Lib)]
    static extern uint MsiRecordReadStream(uint o, uint field, byte[] data, ref uint size);
    [DllImport(Lib)]
    static extern uint MsiViewExecute(uint view, uint record);
    [DllImport(Lib)]
    static extern uint MsiViewFetch(uint view, out uint record);
    [DllImport(Lib)]
    static extern uint MsiCloseHandle(uint h);
    [DllImport(Lib)]
    static extern uint MsiDatabaseCommit(uint db);
    static uint db;
    static string folder = Environment.CurrentDirectory;
    static void Check(uint result, string where = "MSI")
    {
        if (result != 0)
            throw new InvalidOperationException(where + " error " + result);
    }

    // IDT uses lower case for required fields and upper case for nullable fields.
    static void Table(string name, string cols, string types, string keys, params string[] rows)
    {
        var lines = new[]
        {
            cols,
            types,
            name + "|" + keys
        }.Concat(rows).Select(x => x.Replace('|', '\t'));
        File.WriteAllText(name + ".idt", string.Join("\r\n", lines) + "\r\n", Encoding.ASCII);
        Check(MsiDatabaseImport(db, folder, name + ".idt"), name);
    }

    static void Summary()
    {
        Check(MsiGetSummaryInformation(db, null, 20, out var info));
        void S(uint id, string value) => Check(MsiSummaryInfoSetProperty(info, id, 30, 0, IntPtr.Zero, value));
        void I(uint id, int value) => Check(MsiSummaryInfoSetProperty(info, id, 3, value, IntPtr.Zero, null));
        S(2, "Installation Database");
        S(3, "NOUN");
        S(4, "NOUN");
        S(7, "x64;1033");
        S(9, Guid.NewGuid().ToString("B").ToUpperInvariant());
        I(14, 500);
        I(15, 10);
        S(18, "NOUN");
        I(19, 2);
        Check(MsiSummaryInfoPersist(info));
        MsiCloseHandle(info);
    }

    static void Run(string tool, string args)
    {
        using (var proc = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, tool), args) { UseShellExecute = false, CreateNoWindow = true }))
        {
            proc.WaitForExit();
            Check((uint)proc.ExitCode, tool);
        }
    }

    static uint View(string sql, uint record = 0)
    {
        Check(MsiDatabaseOpenView(db, sql.Replace('~', (char)96), out var v));
        Check(MsiViewExecute(v, record));
        return v;
    }

    static void Main()
    {
        string path = Path.GetFullPath("NOUN-Setup.msi");
        Run("makecab.exe", "/D CompressionType=MSZIP NOUN.exe payload.cab");
        Check(MsiOpenDatabase(path, (IntPtr)3, out db));
        Summary();
        Table("Property", "Property|Value", "s72|l0", "Property", "ProductName|NOUN", "ProductVersion|1.0.0", "Manufacturer|NOUN", "ProductLanguage|1033", "ProductCode|{4D718BD2-3499-49F0-AE68-14DF081D68B1}", "UpgradeCode|{81FD0162-BD73-492E-90BC-867DFD3099BB}", "ARPNOMODIFY|1", "ARPCOMMENTS|Desktop quota widget for Windows 11");
        Table("Directory", "Directory|Directory_Parent|DefaultDir", "s72|S72|l255", "Directory", "TARGETDIR||SourceDir", "LocalAppDataFolder|TARGETDIR|.", "UserPrograms|LocalAppDataFolder|Programs", "NounDir|UserPrograms|NOUN", "ProgramMenuFolder|TARGETDIR|.");
        Table("Component", "Component|ComponentId|Directory_|Attributes|Condition|KeyPath", "s72|S38|s72|i2|S255|S72", "Component", "App|{C0726163-BBC7-4955-BE01-12185E2BB1CB}|NounDir|260||InstallMarker");
        Table("Feature", "Feature|Feature_Parent|Title|Description|Display|Level|Directory_|Attributes", "s38|S38|L64|L255|I2|i2|S72|i2", "Feature", "Main||NOUN||1|1|NounDir|0");
        Table("FeatureComponents", "Feature_|Component_", "s38|s72", "Feature_|Component_", "Main|App");
        Table("File", "File|Component_|FileName|FileSize|Version|Language|Attributes|Sequence", "s72|s72|l255|i4|S72|S20|I2|i2", "File", "NOUN.exe|App|NOUN.exe|" + new FileInfo("NOUN.exe").Length + "|1.0.0.0||16384|1");
        Table("Media", "DiskId|LastSequence|DiskPrompt|Cabinet|VolumeLabel|Source", "i2|i2|L64|S255|S32|S72", "DiskId", "1|1||#payload.cab||");
        Table("Registry", "Registry|Root|Key|Name|Value|Component_", "s72|i2|l255|L255|L0|s72", "Registry", @"InstallMarker|1|Software\NOUN|InstallPath|[NounDir]|App");
        Table("Shortcut", "Shortcut|Directory_|Name|Component_|Target|Arguments|Description|Hotkey|Icon_|IconIndex|ShowCmd|WkDir", "s72|s72|l128|s72|s72|S255|L255|I2|S72|I2|I2|S72", "Shortcut", "NounLink|ProgramMenuFolder|NOUN|App|[#NOUN.exe]||NOUN Desktop||||1|NounDir");
        const string fields = "Action|Condition|Sequence", types = "s72|S255|I2";
        Table("InstallUISequence", fields, types, "Action", "CostInitialize||800", "FileCost||900", "CostFinalize||1000", "ExecuteAction||1300");
        Table("InstallExecuteSequence", fields, types, "Action", "CostInitialize||800", "FileCost||900", "CostFinalize||1000", "InstallValidate||1400", "InstallInitialize||1500", "ProcessComponents||1600", "UnpublishFeatures||1800", "RemoveRegistryValues||2600", "RemoveShortcuts||3200", "RemoveFiles||3500", "InstallFiles||4000", "CreateShortcuts||4500", "WriteRegistryValues||5000", "RegisterUser||6000", "RegisterProduct||6100", "PublishFeatures||6300", "PublishProduct||6400", "InstallFinalize||6600");
        Table("AdminExecuteSequence", fields, types, "Action", "CostInitialize||800", "FileCost||900", "CostFinalize||1000", "InstallValidate||1400", "InstallInitialize||1500", "InstallAdminPackage||3900", "InstallFiles||4000", "InstallFinalize||6600");
        var record = MsiCreateRecord(1);
        Check(MsiRecordSetStream(record, 1, Path.GetFullPath("payload.cab")));
        MsiCloseHandle(View("INSERT INTO ~_Streams~ (~Name~,~Data~) VALUES ('payload.cab',?)", record));
        MsiCloseHandle(record);
        Check(MsiDatabaseCommit(db));
        MsiCloseHandle(db);
        Check(MsiOpenDatabase(path, IntPtr.Zero, out db));
        var view = View("SELECT ~Data~ FROM ~_Streams~ WHERE ~Name~='payload.cab'");
        Check(MsiViewFetch(view, out record));
        var bytes = new byte[65536];
        using (var file = File.Create("verify.cab"))
        {
            uint n;
            do
            {
                n = (uint)bytes.Length;
                Check(MsiRecordReadStream(record, 1, bytes, ref n));
                file.Write(bytes, 0, (int)n);
            }
            while (n == bytes.Length);
        }

        MsiCloseHandle(record);
        MsiCloseHandle(view);
        MsiCloseHandle(db);
        var dest = "check-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(dest);
        Run("expand.exe", "verify.cab -F:* -R " + dest);
        if (!File.ReadAllBytes("NOUN.exe").SequenceEqual(File.ReadAllBytes(Path.Combine(dest, "NOUN.exe"))))
            throw new InvalidDataException("MSI payload differs");
        Console.WriteLine("Verified MSI cabinet and payload.");
    }
}
