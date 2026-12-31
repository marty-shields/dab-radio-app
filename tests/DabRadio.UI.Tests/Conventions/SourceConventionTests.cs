using System.Text.RegularExpressions;

namespace DabRadio.UI.Tests.Conventions;

public partial class SourceConventionTests
{
    private static readonly string[] SourceExtensions = ["*.cs", "*.razor"];

    private static readonly string[] BuildExtensions = ["*.csproj", "*.props", "*.targets"];

    [GeneratedRegex(@"\bDateTime(Offset)?\s*\.\s*(Now|UtcNow|Today)\b|\busing\s+static\s+(System\s*\.\s*)?DateTime(Offset)?\s*;")]
    private static partial Regex WallClock();

    [GeneratedRegex(@"\bTimeProvider\s*\.\s*System\b|\busing\s+static\s+(System\s*\.\s*)?TimeProvider\s*;")]
    private static partial Regex SystemTimeProvider();

    [GeneratedRegex(@"sqlite", RegexOptions.IgnoreCase)]
    private static partial Regex SqliteMention();

    [GeneratedRegex(@"//.*$", RegexOptions.Multiline)]
    private static partial Regex TrailingComment();

    [GeneratedRegex(@"^[ \t]*//.*$", RegexOptions.Multiline)]
    private static partial Regex CommentLine();

    [GeneratedRegex(@"<Using\b[^>]*sqlite", RegexOptions.IgnoreCase)]
    private static partial Regex SqliteUsingItem();

    private static readonly string[] Registrar = ["src", "DabRadio.Core", "CoreServiceCollectionExtensions.cs"];

    private static readonly string[] PackageDeclaration =
    [
        RepoFiles.PathOf("Directory.Packages.props"),
        RepoFiles.PathOf("src", "DabRadio.Core", "DabRadio.Core.csproj"),
    ];

    private static readonly string[] ClockRegistration = [".AddSingleton(TimeProvider.System)"];

    private static string Code(string source) => TrailingComment().Replace(CommentLine().Replace(source, ""), "");

    private static string WithoutLines(string source, string[] allowed)
    {
        var remaining = allowed.ToList();
        var kept = source.Split('\n').Where(line => !remaining.Remove(line.Trim()));
        return string.Join('\n', kept);
    }

    private static string Scrub(string file, string source, string[] registration) =>
        WithoutLines(Code(source), file == RepoFiles.PathOf(Registrar) ? registration : []);

    private static IEnumerable<string> ClockReads(string code) =>
        WallClock().Matches(code).Concat(SystemTimeProvider().Matches(code)).Select(m => m.Value);

    private static IEnumerable<TestCaseData> Cases(IEnumerable<string> files) =>
        files.Select(f => new TestCaseData(f).SetArgDisplayNames(Path.GetRelativePath(RepoFiles.Root, f)));

    private static IEnumerable<string> SourceFiles() =>
        SourceExtensions.SelectMany(pattern => RepoFiles.Find(pattern, "src"));

    private static bool IsUnder(string file, params string[] folder) =>
        file.StartsWith(RepoFiles.PathOf(folder) + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    private static IEnumerable<TestCaseData> NonStoriesFiles() =>
        Cases(SourceFiles().Where(f => !IsUnder(f, "src", "DabRadio.UI.Stories")));

    private static IEnumerable<TestCaseData> OutsideTheDatabaseFolder() =>
        Cases(SourceFiles().Where(f => !IsUnder(f, "src", "DabRadio.Core", "Data")));

    private static IEnumerable<TestCaseData> BuildFiles() =>
        Cases(BuildExtensions.SelectMany(pattern => RepoFiles.Find(pattern, "src"))
            .Concat(Directory.EnumerateFiles(RepoFiles.Root, "Directory.Build.*"))
            .Concat([RepoFiles.PathOf("Directory.Packages.props")]));

    private static IEnumerable<TestCaseData> BuildFilesWithoutTheDeclarations() =>
        BuildFiles().Where(testCase => !PackageDeclaration.Contains((string)testCase.Arguments[0]!));

    [TestCaseSource(nameof(NonStoriesFiles))]
    public void Source_ReadsTimeThroughTimeProvider(string file) =>
        Assert.That(ClockReads(Scrub(file, File.ReadAllText(file), ClockRegistration)), Is.Empty,
            "Inject TimeProvider and call GetUtcNow() or GetLocalNow(). Only the registration in CoreServiceCollectionExtensions.cs names TimeProvider.System.");

    [TestCaseSource(nameof(OutsideTheDatabaseFolder))]
    public void Source_DeclaresNoSqlite(string file) =>
        Assert.That(SqliteMention().Matches(Code(File.ReadAllText(file))).Select(m => m.Value), Is.Empty,
            "The database is the episode-progress store's decision, kept in Core's Data folder; no other file names it.");

    [TestCaseSource(nameof(BuildFiles))]
    public void Build_DeclaresNoSqliteUsing(string file) =>
        Assert.That(SqliteUsingItem().Matches(File.ReadAllText(file)).Select(m => m.Value), Is.Empty,
            "Drop the <Using> item for a SQLite type: it reaches every file in the project.");

    [TestCaseSource(nameof(BuildFilesWithoutTheDeclarations))]
    public void Build_DeclaresNoSqlitePackage(string file) =>
        Assert.That(SqliteMention().Matches(File.ReadAllText(file)), Is.Empty,
            "The SQLite package is declared once — pinned in Directory.Packages.props and referenced by Core — and no other build file names it.");

    [TestCase("var t = DateTime.Now;")]
    [TestCase("var t = DateTime.UtcNow;")]
    [TestCase("var t = DateTime.Today;")]
    [TestCase("var t = DateTimeOffset.Now;")]
    [TestCase("var t = DateTimeOffset.UtcNow;")]
    [TestCase("var t = System.DateTime.Now;")]
    [TestCase("var t = DateTime .Now;")]
    [TestCase("var t = DateTime\n    .Now;")]
    [TestCase("var t = DateTime. \r\n UtcNow;")]
    [TestCase("using static System.DateTime;")]
    [TestCase("using static System.DateTimeOffset;")]
    [TestCase("using   static  System . DateTime ;")]
    [TestCase("// old\nvar t = DateTime.Now;")]
    [TestCase("var t = TimeProvider.System.GetUtcNow();")]
    [TestCase("var t = TimeProvider.System.GetLocalNow();")]
    [TestCase("var clock = TimeProvider . System;")]
    [TestCase("using static System.TimeProvider;")]
    public void Clock_CatchesEveryWayToReadIt(string source) =>
        Assert.That(ClockReads(Code(source)), Is.Not.Empty);

    [TestCase("var t = clock.GetUtcNow();")]
    [TestCase("var d = new DateTime(2024, 1, 1);")]
    [TestCase("var d = DateTime.MinValue;")]
    [TestCase("using System;")]
    [TestCase("/// Uses TimeProvider rather than DateTime.Now.")]
    [TestCase("    // not DateTime.UtcNow or DateTimeOffset.Now\nvar t = clock.GetUtcNow();")]
    [TestCase("    // TimeProvider.System is registered once\nvar t = clock.GetUtcNow();")]
    [TestCase("services.AddSingleton(provider);")]
    public void Clock_AllowsTimeProviderAndComments(string source) =>
        Assert.That(ClockReads(Code(source)), Is.Empty);

    [Test]
    public void Clock_AllowsTheRegistrationOnceOnly()
    {
        var registrar = RepoFiles.PathOf(Registrar);
        var once = "services\n    .AddSingleton(TimeProvider.System)\n    .AddX();";
        Assert.That(ClockReads(Scrub(registrar, once, ClockRegistration)), Is.Empty);
        Assert.That(ClockReads(Scrub(registrar, once + "\nvar t = TimeProvider.System.GetUtcNow();", ClockRegistration)), Is.Not.Empty);
        Assert.That(ClockReads(Scrub(RepoFiles.PathOf("src", "DabRadio.Core", "Services", "X.cs"), once, ClockRegistration)), Is.Not.Empty);
    }

    [TestCase("SQLiteAsyncConnection db = Open();")]
    [TestCase("using SQLite;")]
    [TestCase("using Microsoft.Data.Sqlite;")]
    [TestCase("global using Db = SQLite.SQLiteConnection;")]
    [TestCase("@using Db = SQLite.SQLiteConnection")]
    [TestCase("var connection = new SQLiteAsyncConnection(databasePath);")]
    public void Sqlite_CatchesEveryWayToNameTheType(string source) =>
        Assert.That(SqliteMention().Matches(Code(source)), Is.Not.Empty);

    [TestCase("var list = stations.Where(s => s.Name.Contains(term));")]
    [TestCase("/// The JSON cache file under the app's data folder.")]
    [TestCase("    // no database: the station list is re-fetched\nvar x = 1;")]
    [TestCase("public Task ExecuteAsync() => Task.CompletedTask;")]
    [TestCase("var m = \"Execute() was called twice.\";")]
    public void Sqlite_AllowsEverythingElse(string source) =>
        Assert.That(SqliteMention().Matches(Code(source)), Is.Empty);

    [TestCase("<ItemGroup>\n  <Using Include=\"SQLite.SQLiteConnection\" Alias=\"Db\" />\n</ItemGroup>")]
    [TestCase("<Using Include=\"SQLite\" />")]
    [TestCase("<Using Alias=\"Db\" Include=\"Microsoft.Data.Sqlite.SqliteConnection\" />")]
    public void BuildUsing_CatchesASqliteUsingItem(string xml) =>
        Assert.That(SqliteUsingItem().IsMatch(xml));

    [TestCase("<Using Include=\"NUnit.Framework\" />")]
    [TestCase("<PackageReference Include=\"sqlite-net-pcl\" />")]
    [TestCase("<Using Include=\"DabRadio.Core\" Alias=\"Core\" />")]
    public void BuildUsing_AllowsOtherItems(string xml) =>
        Assert.That(SqliteUsingItem().IsMatch(xml), Is.False);
}
