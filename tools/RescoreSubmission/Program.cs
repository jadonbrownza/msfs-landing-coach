using MsfsLandingCoach.Core;

if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: RescoreSubmission <recording.json|recording.json.gz>");
    return 1;
}

var path = args[0];
if (!File.Exists(path))
{
    Console.Error.WriteLine("File not found: " + path);
    return 1;
}

var record = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)
    ? LandingRecord.FromGzip(File.ReadAllBytes(path))
    : LandingRecord.FromJson(File.ReadAllText(path));

var score = record.Rescore();
Console.WriteLine($"claimed {record.ClaimedScore} {record.ClaimedGrade}");
Console.WriteLine($"rescored {score.Score} {score.Grade}");
Console.WriteLine($"app {record.AppVersion} scorer {record.ScorerVersion} schema {record.RecordSchema}");
Console.WriteLine(score.Score == record.ClaimedScore ? "match" : "mismatch");
return score.Score == record.ClaimedScore ? 0 : 2;
