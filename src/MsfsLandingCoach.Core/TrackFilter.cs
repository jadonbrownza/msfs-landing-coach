namespace MsfsLandingCoach.Core;

public static class TrackFilter
{
    public const double MaxDistanceNm = 20;

    public static bool Keep(TrackPoint point)
    {
        var crossNm = point.CrossFt / Geo.FeetPerNauticalMile;
        return Math.Sqrt(point.AlongNm * point.AlongNm + crossNm * crossNm) <= MaxDistanceNm;
    }

    public static List<TrackPoint> Apply(IEnumerable<TrackPoint> track) =>
        SteadyHeight(track.Where(Keep).ToList());

    public static List<TrackPoint> SteadyHeight(IReadOnlyList<TrackPoint> track)
    {
        if (track.Count < 3) return track.ToList();

        var steady = new List<TrackPoint>(track.Count);
        for (var i = 0; i < track.Count; i++)
        {
            var window = new List<double>();
            for (var j = Math.Max(0, i - 5); j <= Math.Min(track.Count - 1, i + 5); j++)
            {
                window.Add(track[j].HeightFt);
            }

            window.Sort();
            var point = track[i];
            steady.Add(new TrackPoint
            {
                AlongNm = point.AlongNm,
                CrossFt = point.CrossFt,
                HeightFt = window[window.Count / 2],
                GlideFt = point.GlideFt,
                OnGround = point.OnGround
            });
        }

        return steady;
    }
}
