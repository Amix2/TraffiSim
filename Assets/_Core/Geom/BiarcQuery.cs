using Unity.Mathematics;

public static class BiarcQuery
{
    /// <summary>Distance from point p to the closest point on the biarc.</summary>
    public static float Distance(in Biarc biarc, float2 p)
    {
        return math.min(Distance(biarc.Arc0, p), Distance(biarc.Arc1, p));
    }

    private static float Distance(in Arc arc, float2 p)
    {
        if (!(arc.Length > 0f)) return float.MaxValue;
        return math.distance(arc.Evaluate(BiarcDistance.ClosestParam(arc, p)).Pos, p);
    }
}

/// <summary>Closest points between two biarcs.</summary>
public struct BiarcDistanceResult
{
    public float Distance;   // 0 if the biarcs touch or cross
    public float SA, SB;     // distance along each biarc (0..Length) to the closest points
    public float2 PointA, PointB;
}

/// <summary>
/// Exact minimum distance between two biarcs (no sampling).
/// Works on each pair of pieces (arc or line) and takes the best of:
///   - intersections (distance 0),
///   - each piece's endpoints against the other piece,
///   - interior/interior critical points (along the line through the circle
///     centres, or along the line's normal through the circle centre).
/// Allocation free and Burst friendly.
/// </summary>
public static class BiarcDistance
{
    private const float TwoPi = 2f * math.PI;
    private const float ParamEps = 1e-4f;      // tolerance when testing "is this point on the arc"
    private const float StraightEps = 1e-4f;   // |k| * L^2 below this: treat the piece as a straight segment

    public static BiarcDistanceResult Distance(in Biarc a, in Biarc b)
    {
        var best = new BiarcDistanceResult { Distance = float.MaxValue };

        for (int i = 0; i < 2; i++)
        {
            Arc pa = i == 0 ? a.Arc0 : a.Arc1;
            float offA = i == 0 ? 0f : a.Arc0.Length;
            if (!(pa.Length > 0f)) continue;

            for (int j = 0; j < 2; j++)
            {
                Arc pb = j == 0 ? b.Arc0 : b.Arc1;
                float offB = j == 0 ? 0f : b.Arc0.Length;
                if (!(pb.Length > 0f)) continue;

                PieceDistance(pa, pb, out float d, out float sa, out float sb);
                if (d < best.Distance)
                {
                    best.Distance = d;
                    best.SA = offA + sa;
                    best.SB = offB + sb;
                }
            }
        }

        best.PointA = a.Evaluate(best.SA).Pos;
        best.PointB = b.Evaluate(best.SB).Pos;
        return best;
    }

    /// <summary>Distance only.</summary>
    public static float DistanceValue(in Biarc a, in Biarc b) => Distance(a, b).Distance;

    // ------------------------------------------------------------------ pieces

    /// <summary>Minimum distance between two single pieces, with the distance along each.</summary>
    public static void PieceDistance(in Arc a, in Arc b, out float dist, out float sa, out float sb)
    {
        dist = float.MaxValue; sa = 0f; sb = 0f;

        // Endpoints of each piece against the other piece.
        float2 a0 = a.StartP, a1 = a.Evaluate(a.Length).Pos;
        float2 b0 = b.StartP, b1 = b.Evaluate(b.Length).Pos;
        Try(a, b, 0f, ClosestParam(b, a0), ref dist, ref sa, ref sb);
        Try(a, b, a.Length, ClosestParam(b, a1), ref dist, ref sa, ref sb);
        Try(a, b, ClosestParam(a, b0), 0f, ref dist, ref sa, ref sb);
        Try(a, b, ClosestParam(a, b1), b.Length, ref dist, ref sa, ref sb);

        bool la = IsStraight(a), lb = IsStraight(b);

        if (la && lb)
        {
            // Segment/segment: only an intersection can beat the endpoint tests.
            float2 r = a1 - a0, s = b1 - b0;
            float den = Cross(r, s);
            if (math.abs(den) > 1e-12f)
            {
                float2 w = b0 - a0;
                float t = Cross(w, s) / den, u = Cross(w, r) / den;
                if (t >= 0f && t <= 1f && u >= 0f && u <= 1f)
                    Try(a, b, t * a.Length, u * b.Length, ref dist, ref sa, ref sb);
            }
            return;
        }

        if (la || lb)
        {
            // Segment/arc.
            Arc line = la ? a : b, arc = la ? b : a;
            float2 p0 = line.StartP, p1 = line.Evaluate(line.Length).Pos, d = p1 - p0;
            float dd = math.dot(d, d);
            if (dd < 1e-12f) return;
            float2 C = Center(arc);
            float R = 1f / math.abs(arc.Curvature);

            // Intersections.
            float2 f = p0 - C;
            float qb = 2f * math.dot(f, d), qc = math.dot(f, f) - R * R;
            float disc = qb * qb - 4f * dd * qc;
            if (disc >= 0f)
            {
                float sq = math.sqrt(disc);
                for (int k = 0; k < 2; k++)
                {
                    float t = (-qb + (k == 0 ? -sq : sq)) / (2f * dd);
                    if (t < 0f || t > 1f) continue;
                    if (OnArc(arc, p0 + t * d, out float sArc))
                        TryOrdered(a, b, la, t * line.Length, sArc, ref dist, ref sa, ref sb);
                }
            }

            // Critical points: arc points on the circle's diameter perpendicular to the line.
            float2 nrm = Perp(d) / math.sqrt(dd);
            for (int k = 0; k < 2; k++)
            {
                float2 q = C + (k == 0 ? -R : R) * nrm;
                float t = math.dot(q - p0, d) / dd;
                if (t < 0f || t > 1f) continue;
                if (OnArc(arc, q, out float sArc))
                    TryOrdered(a, b, la, t * line.Length, sArc, ref dist, ref sa, ref sb);
            }
            return;
        }

        // Arc/arc.
        float2 C1 = Center(a), C2 = Center(b);
        float R1 = 1f / math.abs(a.Curvature), R2 = 1f / math.abs(b.Curvature);
        float2 wv = C2 - C1;
        float dc = math.length(wv);
        if (dc < 1e-6f)
            return; // concentric (e.g. lanes): the endpoint tests above already give |R1 - R2|

        float2 uv = wv / dc;

        // Intersections of the two circles.
        float x = (dc * dc + R1 * R1 - R2 * R2) / (2f * dc);
        float h2 = R1 * R1 - x * x;
        if (h2 >= 0f)
        {
            float h = math.sqrt(h2);
            float2 m = C1 + x * uv, pv = Perp(uv);
            for (int k = 0; k < 2; k++)
            {
                float2 q = m + (k == 0 ? -h : h) * pv;
                if (OnArc(a, q, out float s1) && OnArc(b, q, out float s2))
                    Try(a, b, s1, s2, ref dist, ref sa, ref sb);
            }
        }

        // Critical points: both on the line through the centres.
        for (int k1 = 0; k1 < 2; k1++)
        {
            float2 p = C1 + (k1 == 0 ? -R1 : R1) * uv;
            if (!OnArc(a, p, out float s1)) continue;
            for (int k2 = 0; k2 < 2; k2++)
            {
                float2 q = C2 + (k2 == 0 ? -R2 : R2) * uv;
                if (OnArc(b, q, out float s2))
                    Try(a, b, s1, s2, ref dist, ref sa, ref sb);
            }
        }
    }

    // ----------------------------------------------------------------- helpers

    /// <summary>Distance along the piece to its closest point to q.</summary>
    public static float ClosestParam(in Arc arc, float2 q)
    {
        if (IsStraight(arc))
        {
            float2 p0 = arc.StartP, d = arc.Evaluate(arc.Length).Pos - p0;
            float dd = math.dot(d, d);
            float t = dd > 1e-12f ? math.saturate(math.dot(q - p0, d) / dd) : 0f;
            return t * arc.Length;
        }

        float s = AngleParam(arc, q);
        if (s <= arc.Length) return s;

        // Outside the arc's range: the closest point is one of the endpoints.
        float e0 = math.distancesq(q, arc.StartP);
        float e1 = math.distancesq(q, arc.Evaluate(arc.Length).Pos);
        return e0 <= e1 ? 0f : arc.Length;
    }

    private static bool IsStraight(in Arc arc) => math.abs(arc.Curvature) * arc.Length * arc.Length < StraightEps;

    private static float2 Center(in Arc arc) =>
        arc.StartP + new float2(-arc.StartDir.y, arc.StartDir.x) / arc.Curvature;

    /// <summary>Distance along the arc, in its direction of travel, to the direction of q from the centre (0..2*pi*R).</summary>
    private static float AngleParam(in Arc arc, float2 q)
    {
        float2 C = Center(arc);
        float2 v0 = arc.StartP - C, v = q - C;
        float ang = math.atan2(Cross(v0, v), math.dot(v0, v));
        if (arc.Curvature < 0f) ang = -ang;
        if (ang < 0f) ang += TwoPi;
        return ang / math.abs(arc.Curvature);
    }

    /// <summary>For a point on the arc's circle: is it within the arc, and where.</summary>
    private static bool OnArc(in Arc arc, float2 q, out float s)
    {
        s = AngleParam(arc, q);
        if (s <= arc.Length + ParamEps) { s = math.min(s, arc.Length); return true; }
        if (s >= TwoPi / math.abs(arc.Curvature) - ParamEps) { s = 0f; return true; } // just before the start
        return false;
    }

    private static void Try(in Arc a, in Arc b, float s1, float s2, ref float dist, ref float sa, ref float sb)
    {
        float d = math.distance(a.Evaluate(s1).Pos, b.Evaluate(s2).Pos);
        if (d < dist) { dist = d; sa = s1; sb = s2; }
    }

    /// <summary>Try with parameters given as (line, arc), mapped back to (a, b).</summary>
    private static void TryOrdered(in Arc a, in Arc b, bool aIsLine, float sLine, float sArc,
                           ref float dist, ref float sa, ref float sb)
    {
        if (aIsLine) Try(a, b, sLine, sArc, ref dist, ref sa, ref sb);
        else Try(a, b, sArc, sLine, ref dist, ref sa, ref sb);
    }

    private static float Cross(float2 a, float2 b) => a.x * b.y - a.y * b.x;

    private static float2 Perp(float2 v) => new float2(-v.y, v.x);
}