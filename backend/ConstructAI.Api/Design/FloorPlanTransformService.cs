using ConstructAI.Application.Models.FloorPlan;

namespace ConstructAI.Api.Services;

public static class FloorPlanTransformService
{
    public static void RotateClockwise(FloorPlanSpecDto spec, int clockwiseQuarterTurns)
    {
        if (spec.Levels is null || spec.Levels.Count == 0)
            return;

        var turns = ((clockwiseQuarterTurns % 4) + 4) % 4;
        if (turns == 0)
            return;

        foreach (var level in spec.Levels)
            RotateLevel(level, turns);
    }

    private static void RotateLevel(FloorPlanLevelDto level, int turns)
    {
        var points = CollectLevelPoints(level);
        if (points.Count == 0)
            return;

        var rotated = points.Select(p => RotateCw(p, turns)).ToList();
        var minX = rotated.Min(p => p.X);
        var minY = rotated.Min(p => p.Y);
        var maxX = rotated.Max(p => p.X);
        var maxY = rotated.Max(p => p.Y);

        var walls = level.Walls ?? new List<WallSegmentDto>();
        var rooms = level.Rooms ?? new List<RoomPolygonDto>();

        TransformPoints(walls.Where(w => w.A is not null).Select(w => w.A!), turns, minX, minY);
        TransformPoints(walls.Where(w => w.B is not null).Select(w => w.B!), turns, minX, minY);
        TransformPoints(
            rooms.Where(r => r.Polygon is not null).SelectMany(r => r.Polygon),
            turns,
            minX,
            minY);

        level.WidthM = Round3(maxX - minX);
        level.DepthM = Round3(maxY - minY);
    }

    private static List<Pt> CollectLevelPoints(FloorPlanLevelDto level)
    {
        var points = new List<Pt>();

        if (level.Walls is not null)
        {
            foreach (var wall in level.Walls)
            {
                if (wall.A is not null)
                    points.Add(new Pt(wall.A.XM, wall.A.YM));
                if (wall.B is not null)
                    points.Add(new Pt(wall.B.XM, wall.B.YM));
            }
        }

        if (level.Rooms is not null)
        {
            foreach (var room in level.Rooms)
            {
                if (room.Polygon is null)
                    continue;

                foreach (var p in room.Polygon)
                    points.Add(new Pt(p.XM, p.YM));
            }
        }

        return points;
    }

    private static void TransformPoints(IEnumerable<Vec2Dto> points, int turns, double minX, double minY)
    {
        foreach (var p in points)
        {
            var rotated = RotateCw(new Pt(p.XM, p.YM), turns);
            p.XM = Round3(rotated.X - minX);
            p.YM = Round3(rotated.Y - minY);
        }
    }

    private static Pt RotateCw(Pt p, int turns)
    {
        return turns switch
        {
            1 => new Pt(p.Y, -p.X),   // 90 CW
            2 => new Pt(-p.X, -p.Y),  // 180
            3 => new Pt(-p.Y, p.X),   // 270 CW (90 CCW)
            _ => p
        };
    }

    private static double Round3(double value) => Math.Round(value, 3);

    private readonly record struct Pt(double X, double Y);
}
