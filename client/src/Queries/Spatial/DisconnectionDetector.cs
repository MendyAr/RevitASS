using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Spatial
{
    /// <summary>
    /// Provides methods for finding disconnected and multi-level elements
    /// </summary>
    public class DisconnectionDetector
    {
        private readonly Document _doc;

        public DisconnectionDetector(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Finds elements that span across multiple levels
        /// </summary>
        public string FindMultiLevelElements(string categoryName, int minLevelsSpanned = 2, bool includeDetails = true, int maxResults = 50)
        {
            try
            {
                var result = new StringBuilder();

                // Get all levels sorted by elevation
                var levels = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation)
                    .ToList();

                if (levels.Count < 2)
                {
                    return "Project has less than 2 levels. Cannot check for multi-level elements.";
                }

                result.AppendLine($"=== MULTI-LEVEL ELEMENTS ANALYSIS ===");
                result.AppendLine($"Project has {levels.Count} levels");
                result.AppendLine($"Looking for elements spanning {minLevelsSpanned}+ levels");
                result.AppendLine();

                var multiLevelElements = new List<(Element elem, string baseLevelName, string topLevelName, int levelsSpanned, double heightM)>();

                // Determine which categories to check
                var categoriesToCheck = new List<BuiltInCategory>();
                switch (categoryName.ToLower())
                {
                    case "walls":
                    case "קירות":
                        categoriesToCheck.Add(BuiltInCategory.OST_Walls);
                        break;
                    case "columns":
                    case "עמודים":
                        categoriesToCheck.Add(BuiltInCategory.OST_StructuralColumns);
                        break;
                    case "all":
                    case "הכל":
                        categoriesToCheck.Add(BuiltInCategory.OST_Walls);
                        categoriesToCheck.Add(BuiltInCategory.OST_StructuralColumns);
                        break;
                    default:
                        return $"Error: Unsupported category '{categoryName}'. Use: Walls, Columns, or All";
                }

                foreach (var category in categoriesToCheck)
                {
                    var elements = new FilteredElementCollector(_doc)
                        .OfCategory(category)
                        .WhereElementIsNotElementType()
                        .ToList();

                    foreach (var elem in elements)
                    {
                        var levelInfo = GetElementLevelSpan(elem, levels);
                        if (levelInfo != null && levelInfo.Value.levelsSpanned >= minLevelsSpanned)
                        {
                            multiLevelElements.Add((elem, levelInfo.Value.baseLevelName, levelInfo.Value.topLevelName,
                                levelInfo.Value.levelsSpanned, levelInfo.Value.heightM));
                        }
                    }
                }

                if (multiLevelElements.Count == 0)
                {
                    result.AppendLine($"No elements found spanning {minLevelsSpanned}+ levels.");
                    result.AppendLine();
                    result.AppendLine("All walls and columns are contained within single levels.");
                    return result.ToString();
                }

                // Sort by number of levels spanned (descending), then by height
                multiLevelElements = multiLevelElements
                    .OrderByDescending(e => e.levelsSpanned)
                    .ThenByDescending(e => e.heightM)
                    .Take(maxResults)
                    .ToList();

                result.AppendLine($"Found {multiLevelElements.Count} element(s) spanning multiple levels:");
                result.AppendLine();

                // Group by category
                var groupedByCategory = multiLevelElements.GroupBy(e => e.elem.Category?.Name ?? "Unknown");

                foreach (var categoryGroup in groupedByCategory)
                {
                    result.AppendLine($"▶ {categoryGroup.Key}: {categoryGroup.Count()} element(s)");
                    result.AppendLine();

                    // Group by levels spanned
                    var groupedBySpan = categoryGroup.GroupBy(e => e.levelsSpanned).OrderByDescending(g => g.Key);

                    foreach (var spanGroup in groupedBySpan)
                    {
                        result.AppendLine($"  Spanning {spanGroup.Key} levels ({spanGroup.Count()} elements):");

                        if (includeDetails)
                        {
                            foreach (var item in spanGroup)
                            {
                                result.AppendLine();
                                result.AppendLine($"    • ID: {item.elem.Id.Value}");
                                result.AppendLine($"      Type: {GetElementTypeName(item.elem)}");
                                result.AppendLine($"      Base Level: {item.baseLevelName}");
                                result.AppendLine($"      Top Level: {item.topLevelName}");
                                result.AppendLine($"      Height: {item.heightM:F2} m");
                            }
                        }
                        else
                        {
                            // Just show IDs
                            var ids = spanGroup.Select(e => e.elem.Id.Value.ToString());
                            result.AppendLine($"      IDs: {string.Join(", ", ids)}");
                        }
                        result.AppendLine();
                    }
                }

                // Summary statistics
                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total multi-level elements: {multiLevelElements.Count}");

                var wallCount = multiLevelElements.Count(e => e.elem.Category?.Id.Value == (int)BuiltInCategory.OST_Walls);
                var columnCount = multiLevelElements.Count(e => e.elem.Category?.Id.Value == (int)BuiltInCategory.OST_StructuralColumns);

                if (wallCount > 0) result.AppendLine($"  - Walls: {wallCount}");
                if (columnCount > 0) result.AppendLine($"  - Columns: {columnCount}");

                var maxSpan = multiLevelElements.Max(e => e.levelsSpanned);
                result.AppendLine($"Maximum levels spanned: {maxSpan}");

                var tallest = multiLevelElements.OrderByDescending(e => e.heightM).First();
                result.AppendLine($"Tallest element: ID {tallest.elem.Id.Value} ({tallest.heightM:F2} m)");

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error finding multi-level elements: {ex.Message}";
            }
        }

        /// <summary>
        /// Finds disconnected/floating elements that are not properly connected to other elements
        /// </summary>
        public string FindDisconnectedElements(string checkType, string levelName = null, double toleranceCm = 10, bool includeDetails = true, int maxResults = 50)
        {
            try
            {
                var result = new StringBuilder();
                double toleranceFt = toleranceCm / 30.48; // Convert cm to feet

                result.AppendLine($"=== DISCONNECTED ELEMENTS ANALYSIS ===");
                result.AppendLine($"Tolerance: {toleranceCm} cm");
                if (!string.IsNullOrEmpty(levelName))
                    result.AppendLine($"Level filter: {levelName}");
                result.AppendLine();

                Level filterLevel = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    filterLevel = FindLevelByName(levelName);
                }

                int totalIssues = 0;
                var checksToRun = new List<string>();

                switch (checkType.ToLower())
                {
                    case "all":
                        checksToRun.AddRange(new[] { "columns_no_floor", "beams_no_support", "walls_no_connection", "doors_no_host", "floors_no_support" });
                        break;
                    default:
                        checksToRun.Add(checkType.ToLower());
                        break;
                }

                foreach (var check in checksToRun)
                {
                    switch (check)
                    {
                        case "columns_no_floor":
                            totalIssues += CheckColumnsNotOnFloors(result, filterLevel, toleranceFt, includeDetails, maxResults);
                            break;
                        case "beams_no_support":
                            totalIssues += CheckBeamsNoSupport(result, filterLevel, toleranceFt, includeDetails, maxResults);
                            break;
                        case "walls_no_connection":
                            totalIssues += CheckWallsNoConnection(result, filterLevel, toleranceFt, includeDetails, maxResults);
                            break;
                        case "doors_no_host":
                            totalIssues += CheckDoorsWindowsNoHost(result, filterLevel, includeDetails, maxResults);
                            break;
                        case "floors_no_support":
                            totalIssues += CheckFloorsNoSupport(result, filterLevel, toleranceFt, includeDetails, maxResults);
                            break;
                    }
                }

                // Summary
                result.AppendLine("=== SUMMARY ===");
                if (totalIssues == 0)
                {
                    result.AppendLine("No disconnected elements found!");
                }
                else
                {
                    result.AppendLine($"Total issues found: {totalIssues}");
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error finding disconnected elements: {ex.Message}";
            }
        }

        /// <summary>
        /// Finds 'hanging columns' (עמודים תלויים) - columns that sit on a floor but have NO structural support
        /// (wall or column) continuing below that floor at the same XY position.
        ///
        /// A column is 'hanging' when:
        /// 1. The column is positioned on a floor slab
        /// 2. There is NO wall or column directly below that floor at the same XY position
        ///
        /// A column is NOT hanging when there IS a wall or column below the floor continuing the load path.
        /// </summary>
        public string FindHangingColumns(string levelName = null, double toleranceCm = 30, bool includeDetails = true, int maxResults = 50)
        {
            try
            {
                var result = new StringBuilder();
                double toleranceFt = toleranceCm / 30.48; // Convert cm to feet

                result.AppendLine("=== HANGING COLUMNS ANALYSIS (עמודים תלויים) ===");
                result.AppendLine();
                result.AppendLine("Definition: A column is 'hanging' when it sits on a floor but has NO wall or column below that floor to continue the load path.");
                result.AppendLine($"Tolerance: {toleranceCm} cm");
                if (!string.IsNullOrEmpty(levelName))
                    result.AppendLine($"Level filter: {levelName}");
                result.AppendLine();

                // Get all levels sorted by elevation
                var levels = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation)
                    .ToList();

                if (levels.Count < 2)
                {
                    result.AppendLine("Project has less than 2 levels. Cannot check for hanging columns (need at least 2 levels to check support below).");
                    return result.ToString();
                }

                // Get all floors
                var allFloors = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_Floors)
                    .WhereElementIsNotElementType()
                    .Cast<Floor>()
                    .ToList();

                if (allFloors.Count == 0)
                {
                    result.AppendLine("No floors in project. Cannot check for hanging columns.");
                    return result.ToString();
                }

                // Get all columns
                var columnsCollector = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_StructuralColumns)
                    .WhereElementIsNotElementType();

                Level filterLevel = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    filterLevel = FindLevelByName(levelName);
                    if (filterLevel != null)
                    {
                        columnsCollector = columnsCollector.WherePasses(new ElementLevelFilter(filterLevel.Id));
                    }
                }

                var columns = columnsCollector.ToList();

                if (columns.Count == 0)
                {
                    result.AppendLine("No columns found in project.");
                    return result.ToString();
                }

                // Get all walls (potential support below)
                var allWalls = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_Walls)
                    .WhereElementIsNotElementType()
                    .ToList();

                // Get all columns (potential support below - for stacked columns)
                var allColumnsForSupport = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_StructuralColumns)
                    .WhereElementIsNotElementType()
                    .ToList();

                var hangingColumns = new List<(Element column, XYZ location, string floorLevel, string reason)>();
                var supportedColumns = new List<(Element column, string supportType)>();

                foreach (var column in columns)
                {
                    var columnBB = column.get_BoundingBox(null);
                    if (columnBB == null) continue;

                    XYZ columnBasePoint = GetElementCenterPoint(column);
                    if (columnBasePoint == null) continue;

                    double columnBaseZ = columnBB.Min.Z;

                    // Find the floor this column sits on
                    Floor supportingFloor = null;
                    foreach (var floor in allFloors)
                    {
                        var floorBB = floor.get_BoundingBox(null);
                        if (floorBB == null) continue;

                        // Check if column XY is within floor bounds
                        if (columnBasePoint.X >= floorBB.Min.X - toleranceFt && columnBasePoint.X <= floorBB.Max.X + toleranceFt &&
                            columnBasePoint.Y >= floorBB.Min.Y - toleranceFt && columnBasePoint.Y <= floorBB.Max.Y + toleranceFt)
                        {
                            // Check if column base is at floor top (column sits on this floor)
                            if (Math.Abs(columnBaseZ - floorBB.Max.Z) < toleranceFt)
                            {
                                supportingFloor = floor;
                                break;
                            }
                        }
                    }

                    // If column doesn't sit on any floor, skip (different issue - floating column)
                    if (supportingFloor == null)
                    {
                        continue;
                    }

                    var floorBB2 = supportingFloor.get_BoundingBox(null);
                    double floorBottomZ = floorBB2.Min.Z;

                    // Now check if there's structural support BELOW the floor at this XY position
                    bool hasWallBelow = false;
                    bool hasColumnBelow = false;

                    // Check for walls below the floor at this XY position
                    foreach (var wall in allWalls)
                    {
                        var wallBB = wall.get_BoundingBox(null);
                        if (wallBB == null) continue;

                        // Wall must be below or at the floor bottom
                        if (wallBB.Max.Z < floorBottomZ - toleranceFt)
                            continue; // Wall is too far below

                        if (wallBB.Max.Z > floorBottomZ + toleranceFt)
                        {
                            // Wall top should be at or just below floor bottom
                            // This means the wall reaches up to support the floor
                            if (!(wallBB.Min.Z < floorBottomZ && wallBB.Max.Z >= floorBottomZ - toleranceFt))
                                continue;
                        }

                        // Check if column XY is within wall XY bounds (wall is under the column)
                        if (columnBasePoint.X >= wallBB.Min.X - toleranceFt && columnBasePoint.X <= wallBB.Max.X + toleranceFt &&
                            columnBasePoint.Y >= wallBB.Min.Y - toleranceFt && columnBasePoint.Y <= wallBB.Max.Y + toleranceFt)
                        {
                            hasWallBelow = true;
                            break;
                        }
                    }

                    // Check for columns below the floor at this XY position (stacked columns)
                    if (!hasWallBelow)
                    {
                        foreach (var otherColumn in allColumnsForSupport)
                        {
                            if (otherColumn.Id == column.Id) continue;

                            var otherBB = otherColumn.get_BoundingBox(null);
                            if (otherBB == null) continue;

                            // Check if column provides support at this floor level:
                            // - Column top must be at or above floor bottom (reaches the floor)
                            // - Column base must be below floor bottom (comes from below)
                            // This handles both: columns terminating at floor AND multi-story columns passing through
                            if (otherBB.Max.Z < floorBottomZ - toleranceFt)
                                continue;  // Column top is too far below floor - no support
                            if (otherBB.Min.Z > floorBottomZ + toleranceFt)
                                continue;  // Column base is above floor - not providing support from below

                            // Check XY alignment
                            XYZ otherPoint = GetElementCenterPoint(otherColumn);
                            if (otherPoint == null) continue;

                            double xyDistance = Math.Sqrt(
                                Math.Pow(columnBasePoint.X - otherPoint.X, 2) +
                                Math.Pow(columnBasePoint.Y - otherPoint.Y, 2));

                            if (xyDistance < toleranceFt)
                            {
                                hasColumnBelow = true;
                                break;
                            }
                        }
                    }

                    // Determine column status
                    if (!hasWallBelow && !hasColumnBelow)
                    {
                        // This is a HANGING column
                        var floorLevel = GetElementLevelName(supportingFloor);
                        hangingColumns.Add((column, columnBasePoint, floorLevel, "No wall or column below floor"));
                    }
                    else
                    {
                        string supportType = hasWallBelow ? "Wall below" : "Column below (stacked)";
                        supportedColumns.Add((column, supportType));
                    }
                }

                // Report results
                if (hangingColumns.Count == 0)
                {
                    result.AppendLine("✓ No hanging columns found!");
                    result.AppendLine();
                    result.AppendLine($"All {columns.Count} columns that sit on floors have structural support (wall or column) below.");
                    return result.ToString();
                }

                result.AppendLine($"⚠ Found {hangingColumns.Count} HANGING COLUMN(S):");
                result.AppendLine();

                // Group by level
                var groupedByLevel = hangingColumns.GroupBy(h => h.floorLevel).OrderBy(g => g.Key);

                foreach (var levelGroup in groupedByLevel)
                {
                    result.AppendLine($"▶ Floor Level: {levelGroup.Key} ({levelGroup.Count()} hanging columns)");
                    result.AppendLine();

                    foreach (var item in levelGroup.Take(maxResults))
                    {
                        if (includeDetails)
                        {
                            result.AppendLine($"  • Column ID: {item.column.Id.Value}");
                            result.AppendLine($"    Type: {GetElementTypeName(item.column)}");
                            result.AppendLine($"    Location: ({item.location.X * 0.3048:F2}m, {item.location.Y * 0.3048:F2}m)");
                            result.AppendLine($"    Issue: {item.reason}");
                            result.AppendLine();
                        }
                        else
                        {
                            result.AppendLine($"  • ID: {item.column.Id.Value}");
                        }
                    }
                }

                // Summary
                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total columns checked: {columns.Count}");
                result.AppendLine($"Hanging columns (no support below floor): {hangingColumns.Count}");
                result.AppendLine($"Properly supported columns: {supportedColumns.Count}");
                result.AppendLine();
                result.AppendLine("Note: Hanging columns sit on a floor but have no wall or column below that floor to continue the structural load path downward.");

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error finding hanging columns: {ex.Message}";
            }
        }

        private string GetElementLevelName(Element element)
        {
            try
            {
                // Try generic level parameter first
                var levelParam = element.get_Parameter(BuiltInParameter.LEVEL_PARAM);
                if (levelParam != null && levelParam.HasValue)
                {
                    var levelId = levelParam.AsElementId();
                    var level = _doc.GetElement(levelId) as Level;
                    if (level != null) return level.Name;
                }

                // Try floor-specific parameter (SCHEDULE_LEVEL_PARAM works for floors)
                if (element is Floor)
                {
                    var floorLevelParam = element.get_Parameter(BuiltInParameter.SCHEDULE_LEVEL_PARAM);
                    if (floorLevelParam != null && floorLevelParam.HasValue)
                    {
                        var levelId = floorLevelParam.AsElementId();
                        var level = _doc.GetElement(levelId) as Level;
                        if (level != null) return level.Name;
                    }
                }

                return "Unknown";
            }
            catch
            {
                return "Unknown";
            }
        }

        #region Private Helper Methods

        private (string baseLevelName, string topLevelName, int levelsSpanned, double heightM)? GetElementLevelSpan(Element element, List<Level> levels)
        {
            try
            {
                double baseElevation = 0;
                double topElevation = 0;
                string baseLevelName = "Unknown";
                string topLevelName = "Unknown";

                // For Walls
                if (element is Wall wall)
                {
                    var baseConstraintParam = wall.get_Parameter(BuiltInParameter.WALL_BASE_CONSTRAINT);
                    if (baseConstraintParam != null && baseConstraintParam.HasValue)
                    {
                        var baseLevelId = baseConstraintParam.AsElementId();
                        var baseLevel = _doc.GetElement(baseLevelId) as Level;
                        if (baseLevel != null)
                        {
                            baseLevelName = baseLevel.Name;
                            baseElevation = baseLevel.Elevation;

                            var baseOffsetParam = wall.get_Parameter(BuiltInParameter.WALL_BASE_OFFSET);
                            if (baseOffsetParam != null && baseOffsetParam.HasValue)
                            {
                                baseElevation += baseOffsetParam.AsDouble();
                            }
                        }
                    }

                    var topConstraintParam = wall.get_Parameter(BuiltInParameter.WALL_HEIGHT_TYPE);
                    if (topConstraintParam != null && topConstraintParam.HasValue)
                    {
                        var topLevelId = topConstraintParam.AsElementId();
                        var topLevel = _doc.GetElement(topLevelId) as Level;
                        if (topLevel != null)
                        {
                            topLevelName = topLevel.Name;
                            topElevation = topLevel.Elevation;

                            var topOffsetParam = wall.get_Parameter(BuiltInParameter.WALL_TOP_OFFSET);
                            if (topOffsetParam != null && topOffsetParam.HasValue)
                            {
                                topElevation += topOffsetParam.AsDouble();
                            }
                        }
                        else
                        {
                            var heightParam = wall.get_Parameter(BuiltInParameter.WALL_USER_HEIGHT_PARAM);
                            if (heightParam != null && heightParam.HasValue)
                            {
                                topElevation = baseElevation + heightParam.AsDouble();
                                topLevelName = FindNearestLevel(topElevation, levels)?.Name ?? "Unconnected";
                            }
                        }
                    }
                }
                // For Columns
                else if (element is FamilyInstance fi && element.Category?.Id.Value == (int)BuiltInCategory.OST_StructuralColumns)
                {
                    var baseLevelParam = fi.get_Parameter(BuiltInParameter.FAMILY_BASE_LEVEL_PARAM);
                    if (baseLevelParam != null && baseLevelParam.HasValue)
                    {
                        var baseLevelId = baseLevelParam.AsElementId();
                        var baseLevel = _doc.GetElement(baseLevelId) as Level;
                        if (baseLevel != null)
                        {
                            baseLevelName = baseLevel.Name;
                            baseElevation = baseLevel.Elevation;

                            var baseOffsetParam = fi.get_Parameter(BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM);
                            if (baseOffsetParam != null && baseOffsetParam.HasValue)
                            {
                                baseElevation += baseOffsetParam.AsDouble();
                            }
                        }
                    }

                    var topLevelParam = fi.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_PARAM);
                    if (topLevelParam != null && topLevelParam.HasValue)
                    {
                        var topLevelId = topLevelParam.AsElementId();
                        var topLevel = _doc.GetElement(topLevelId) as Level;
                        if (topLevel != null)
                        {
                            topLevelName = topLevel.Name;
                            topElevation = topLevel.Elevation;

                            var topOffsetParam = fi.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM);
                            if (topOffsetParam != null && topOffsetParam.HasValue)
                            {
                                topElevation += topOffsetParam.AsDouble();
                            }
                        }
                    }

                    if (topElevation == 0 || topElevation <= baseElevation)
                    {
                        var bb = element.get_BoundingBox(null);
                        if (bb != null)
                        {
                            topElevation = bb.Max.Z;
                            topLevelName = FindNearestLevel(topElevation, levels)?.Name ?? "Unconnected";
                        }
                    }
                }
                else
                {
                    var bb = element.get_BoundingBox(null);
                    if (bb != null)
                    {
                        baseElevation = bb.Min.Z;
                        topElevation = bb.Max.Z;
                        baseLevelName = FindNearestLevel(baseElevation, levels)?.Name ?? "Unknown";
                        topLevelName = FindNearestLevel(topElevation, levels)?.Name ?? "Unknown";
                    }
                }

                if (topElevation <= baseElevation)
                {
                    return null;
                }

                int levelsSpanned = CountLevelsInRange(baseElevation, topElevation, levels);
                double heightM = (topElevation - baseElevation) * 0.3048;

                return (baseLevelName, topLevelName, levelsSpanned, heightM);
            }
            catch
            {
                return null;
            }
        }

        private Level FindNearestLevel(double elevation, List<Level> levels)
        {
            Level nearest = null;
            double minDiff = double.MaxValue;

            foreach (var level in levels)
            {
                double diff = Math.Abs(level.Elevation - elevation);
                if (diff < minDiff)
                {
                    minDiff = diff;
                    nearest = level;
                }
            }

            return nearest;
        }

        private int CountLevelsInRange(double baseElevation, double topElevation, List<Level> levels)
        {
            int count = 0;
            const double tolerance = 0.01;

            foreach (var level in levels)
            {
                if (level.Elevation >= baseElevation - tolerance && level.Elevation <= topElevation + tolerance)
                {
                    count++;
                }
            }

            if (count == 0)
            {
                for (int i = 0; i < levels.Count - 1; i++)
                {
                    if (baseElevation <= levels[i].Elevation && topElevation >= levels[i + 1].Elevation)
                    {
                        count = Math.Max(count, 2);
                    }
                }
            }

            return Math.Max(count, 1);
        }

        private int CheckColumnsNotOnFloors(StringBuilder result, Level filterLevel, double toleranceFt, bool includeDetails, int maxResults)
        {
            result.AppendLine("▶ COLUMNS NOT ON FLOORS:");
            result.AppendLine();

            var floors = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_Floors)
                .WhereElementIsNotElementType()
                .Cast<Floor>()
                .ToList();

            if (floors.Count == 0)
            {
                result.AppendLine("  No floors in project to check against.");
                result.AppendLine();
                return 0;
            }

            var columnsCollector = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_StructuralColumns)
                .WhereElementIsNotElementType();

            if (filterLevel != null)
            {
                columnsCollector = columnsCollector.WherePasses(new ElementLevelFilter(filterLevel.Id));
            }

            var columns = columnsCollector.ToList();
            var floatingColumns = new List<(Element column, XYZ location)>();

            foreach (var column in columns)
            {
                var columnPoint = GetElementCenterPoint(column);
                if (columnPoint == null) continue;

                bool isOnFloor = false;
                foreach (var floor in floors)
                {
                    var floorBB = floor.get_BoundingBox(null);
                    if (floorBB == null) continue;

                    if (columnPoint.X >= floorBB.Min.X - toleranceFt && columnPoint.X <= floorBB.Max.X + toleranceFt &&
                        columnPoint.Y >= floorBB.Min.Y - toleranceFt && columnPoint.Y <= floorBB.Max.Y + toleranceFt)
                    {
                        var columnBB = column.get_BoundingBox(null);
                        if (columnBB != null)
                        {
                            double columnBase = columnBB.Min.Z;
                            if (Math.Abs(columnBase - floorBB.Max.Z) < toleranceFt ||
                                Math.Abs(columnBase - floorBB.Min.Z) < toleranceFt)
                            {
                                isOnFloor = true;
                                break;
                            }
                        }
                    }
                }

                if (!isOnFloor)
                {
                    floatingColumns.Add((column, columnPoint));
                }
            }

            if (floatingColumns.Count == 0)
            {
                result.AppendLine("  All columns are properly positioned on floors.");
                result.AppendLine();
                return 0;
            }

            result.AppendLine($"  Found {floatingColumns.Count} floating column(s):");
            result.AppendLine();

            foreach (var item in floatingColumns.Take(maxResults))
            {
                if (includeDetails)
                {
                    result.AppendLine($"    • ID: {item.column.Id.Value}");
                    result.AppendLine($"      Type: {GetElementTypeName(item.column)}");
                    result.AppendLine($"      Location: ({item.location.X * 0.3048:F2}m, {item.location.Y * 0.3048:F2}m)");
                    result.AppendLine();
                }
            }

            if (floatingColumns.Count > maxResults)
            {
                result.AppendLine($"  ... and {floatingColumns.Count - maxResults} more");
            }
            result.AppendLine();

            return floatingColumns.Count;
        }

        private int CheckBeamsNoSupport(StringBuilder result, Level filterLevel, double toleranceFt, bool includeDetails, int maxResults)
        {
            result.AppendLine("▶ BEAMS WITHOUT PROPER SUPPORT:");
            result.AppendLine();

            var columns = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_StructuralColumns)
                .WhereElementIsNotElementType()
                .ToList();

            var walls = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_Walls)
                .WhereElementIsNotElementType()
                .Cast<Wall>()
                .Where(w => w.WallType.Kind == WallKind.Basic)
                .Cast<Element>()
                .ToList();

            var supports = columns.Concat(walls).ToList();

            if (supports.Count == 0)
            {
                result.AppendLine("  No columns or walls in project to check against.");
                result.AppendLine();
                return 0;
            }

            var supportBounds = new List<BoundingBoxXYZ>();
            foreach (var support in supports)
            {
                var bb = support.get_BoundingBox(null);
                if (bb != null) supportBounds.Add(bb);
            }

            var beamsCollector = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_StructuralFraming)
                .WhereElementIsNotElementType();

            if (filterLevel != null)
            {
                beamsCollector = beamsCollector.WherePasses(new ElementLevelFilter(filterLevel.Id));
            }

            var beams = beamsCollector.ToList();
            var unsupportedBeams = new List<(Element beam, string issue)>();

            foreach (var beam in beams)
            {
                if (!(beam.Location is LocationCurve lc)) continue;

                var curve = lc.Curve;
                var startPoint = curve.GetEndPoint(0);
                var endPoint = curve.GetEndPoint(1);

                bool startSupported = IsPointNearSupport(startPoint, supportBounds, toleranceFt);
                bool endSupported = IsPointNearSupport(endPoint, supportBounds, toleranceFt);

                if (!startSupported && !endSupported)
                {
                    unsupportedBeams.Add((beam, "Both ends floating"));
                }
                else if (!startSupported)
                {
                    unsupportedBeams.Add((beam, "Start end floating"));
                }
                else if (!endSupported)
                {
                    unsupportedBeams.Add((beam, "End floating"));
                }
            }

            if (unsupportedBeams.Count == 0)
            {
                result.AppendLine("  All beams are properly supported.");
                result.AppendLine();
                return 0;
            }

            result.AppendLine($"  Found {unsupportedBeams.Count} beam(s) without proper support:");
            result.AppendLine();

            foreach (var item in unsupportedBeams.Take(maxResults))
            {
                if (includeDetails)
                {
                    result.AppendLine($"    • ID: {item.beam.Id.Value}");
                    result.AppendLine($"      Type: {GetElementTypeName(item.beam)}");
                    result.AppendLine($"      Issue: {item.issue}");
                    result.AppendLine();
                }
            }

            if (unsupportedBeams.Count > maxResults)
            {
                result.AppendLine($"  ... and {unsupportedBeams.Count - maxResults} more");
            }
            result.AppendLine();

            return unsupportedBeams.Count;
        }

        private bool IsPointNearSupport(XYZ point, List<BoundingBoxXYZ> supportBounds, double tolerance)
        {
            foreach (var bb in supportBounds)
            {
                if (point.X >= bb.Min.X - tolerance && point.X <= bb.Max.X + tolerance &&
                    point.Y >= bb.Min.Y - tolerance && point.Y <= bb.Max.Y + tolerance &&
                    point.Z >= bb.Min.Z - tolerance && point.Z <= bb.Max.Z + tolerance)
                {
                    return true;
                }
            }
            return false;
        }

        private int CheckWallsNoConnection(StringBuilder result, Level filterLevel, double toleranceFt, bool includeDetails, int maxResults)
        {
            result.AppendLine("▶ WALLS WITH UNCONNECTED ENDS:");
            result.AppendLine();

            var wallsCollector = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_Walls)
                .WhereElementIsNotElementType();

            if (filterLevel != null)
            {
                wallsCollector = wallsCollector.WherePasses(new ElementLevelFilter(filterLevel.Id));
            }

            var walls = wallsCollector.Cast<Wall>().ToList();

            if (walls.Count < 2)
            {
                result.AppendLine("  Not enough walls to check connections.");
                result.AppendLine();
                return 0;
            }

            var wallEndpoints = new List<(Wall wall, XYZ start, XYZ end)>();
            foreach (var wall in walls)
            {
                if (wall.Location is LocationCurve lc)
                {
                    var curve = lc.Curve;
                    wallEndpoints.Add((wall, curve.GetEndPoint(0), curve.GetEndPoint(1)));
                }
            }

            var disconnectedWalls = new List<(Wall wall, string issue)>();

            foreach (var (wall, start, end) in wallEndpoints)
            {
                bool startConnected = false;
                bool endConnected = false;

                foreach (var (otherWall, otherStart, otherEnd) in wallEndpoints)
                {
                    if (wall.Id == otherWall.Id) continue;

                    if (!startConnected)
                    {
                        if (start.DistanceTo(otherStart) < toleranceFt ||
                            start.DistanceTo(otherEnd) < toleranceFt)
                        {
                            startConnected = true;
                        }
                    }

                    if (!endConnected)
                    {
                        if (end.DistanceTo(otherStart) < toleranceFt ||
                            end.DistanceTo(otherEnd) < toleranceFt)
                        {
                            endConnected = true;
                        }
                    }

                    if (startConnected && endConnected) break;
                }

                if (!startConnected && !endConnected)
                {
                    disconnectedWalls.Add((wall, "Both ends free"));
                }
                else if (!startConnected)
                {
                    disconnectedWalls.Add((wall, "Start end free"));
                }
                else if (!endConnected)
                {
                    disconnectedWalls.Add((wall, "End free"));
                }
            }

            if (disconnectedWalls.Count == 0)
            {
                result.AppendLine("  All walls are properly connected.");
                result.AppendLine();
                return 0;
            }

            var bothEndsFree = disconnectedWalls.Where(w => w.issue == "Both ends free").ToList();
            var oneEndFree = disconnectedWalls.Where(w => w.issue != "Both ends free").ToList();

            result.AppendLine($"  Found {bothEndsFree.Count} wall(s) with both ends free:");
            result.AppendLine($"  Found {oneEndFree.Count} wall(s) with one end free:");
            result.AppendLine();

            foreach (var item in bothEndsFree.Take(maxResults))
            {
                if (includeDetails)
                {
                    result.AppendLine($"    • ID: {item.wall.Id.Value} - {item.issue}");
                    result.AppendLine($"      Type: {GetElementTypeName(item.wall)}");
                    result.AppendLine();
                }
            }

            result.AppendLine();
            return disconnectedWalls.Count;
        }

        private int CheckDoorsWindowsNoHost(StringBuilder result, Level filterLevel, bool includeDetails, int maxResults)
        {
            result.AppendLine("▶ DOORS/WINDOWS WITHOUT PROPER HOST:");
            result.AppendLine();

            var orphanElements = new List<(Element elem, string category)>();

            var doorsCollector = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_Doors)
                .WhereElementIsNotElementType();

            if (filterLevel != null)
            {
                doorsCollector = doorsCollector.WherePasses(new ElementLevelFilter(filterLevel.Id));
            }

            foreach (var door in doorsCollector)
            {
                if (door is FamilyInstance fi)
                {
                    var host = fi.Host;
                    if (host == null || !(host is Wall))
                    {
                        orphanElements.Add((door, "Door"));
                    }
                }
            }

            var windowsCollector = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_Windows)
                .WhereElementIsNotElementType();

            if (filterLevel != null)
            {
                windowsCollector = windowsCollector.WherePasses(new ElementLevelFilter(filterLevel.Id));
            }

            foreach (var window in windowsCollector)
            {
                if (window is FamilyInstance fi)
                {
                    var host = fi.Host;
                    if (host == null || !(host is Wall))
                    {
                        orphanElements.Add((window, "Window"));
                    }
                }
            }

            if (orphanElements.Count == 0)
            {
                result.AppendLine("  All doors and windows are properly hosted in walls.");
                result.AppendLine();
                return 0;
            }

            result.AppendLine($"  Found {orphanElements.Count} element(s) without proper host:");
            result.AppendLine();

            foreach (var item in orphanElements.Take(maxResults))
            {
                if (includeDetails)
                {
                    result.AppendLine($"    • {item.category} ID: {item.elem.Id.Value}");
                    result.AppendLine($"      Type: {GetElementTypeName(item.elem)}");
                    result.AppendLine();
                }
            }

            result.AppendLine();
            return orphanElements.Count;
        }

        private int CheckFloorsNoSupport(StringBuilder result, Level filterLevel, double toleranceFt, bool includeDetails, int maxResults)
        {
            result.AppendLine("▶ FLOORS WITHOUT PROPER SUPPORT:");
            result.AppendLine();

            var walls = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_Walls)
                .WhereElementIsNotElementType()
                .ToList();

            var columns = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_StructuralColumns)
                .WhereElementIsNotElementType()
                .ToList();

            if (walls.Count == 0 && columns.Count == 0)
            {
                result.AppendLine("  No walls or columns to check support against.");
                result.AppendLine();
                return 0;
            }

            var supportLocations = new List<BoundingBoxXYZ>();
            foreach (var wall in walls)
            {
                var bb = wall.get_BoundingBox(null);
                if (bb != null) supportLocations.Add(bb);
            }
            foreach (var column in columns)
            {
                var bb = column.get_BoundingBox(null);
                if (bb != null) supportLocations.Add(bb);
            }

            var floorsCollector = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_Floors)
                .WhereElementIsNotElementType();

            if (filterLevel != null)
            {
                floorsCollector = floorsCollector.WherePasses(new ElementLevelFilter(filterLevel.Id));
            }

            var floors = floorsCollector.ToList();
            var unsupportedFloors = new List<(Element floor, int supportCount)>();

            foreach (var floor in floors)
            {
                var floorBB = floor.get_BoundingBox(null);
                if (floorBB == null) continue;

                double floorZ = floorBB.Min.Z;
                int supportCount = 0;

                foreach (var supportBB in supportLocations)
                {
                    if (supportBB.Max.Z >= floorZ - toleranceFt &&
                        supportBB.Min.Z <= floorZ + toleranceFt)
                    {
                        if (supportBB.Max.X >= floorBB.Min.X - toleranceFt &&
                            supportBB.Min.X <= floorBB.Max.X + toleranceFt &&
                            supportBB.Max.Y >= floorBB.Min.Y - toleranceFt &&
                            supportBB.Min.Y <= floorBB.Max.Y + toleranceFt)
                        {
                            supportCount++;
                        }
                    }
                }

                if (supportCount < 2)
                {
                    unsupportedFloors.Add((floor, supportCount));
                }
            }

            if (unsupportedFloors.Count == 0)
            {
                result.AppendLine("  All floors have adequate support.");
                result.AppendLine();
                return 0;
            }

            result.AppendLine($"  Found {unsupportedFloors.Count} floor(s) with insufficient support:");
            result.AppendLine();

            foreach (var item in unsupportedFloors.Take(maxResults))
            {
                if (includeDetails)
                {
                    result.AppendLine($"    • ID: {item.floor.Id.Value}");
                    result.AppendLine($"      Type: {GetElementTypeName(item.floor)}");
                    result.AppendLine($"      Support count: {item.supportCount} (minimum 2 recommended)");
                    result.AppendLine();
                }
            }

            result.AppendLine();
            return unsupportedFloors.Count;
        }

        private XYZ GetElementCenterPoint(Element element)
        {
            try
            {
                if (element.Location is LocationPoint lp)
                {
                    return lp.Point;
                }

                if (element.Location is LocationCurve lc)
                {
                    var curve = lc.Curve;
                    return (curve.GetEndPoint(0) + curve.GetEndPoint(1)) / 2;
                }

                var bb = element.get_BoundingBox(null);
                if (bb != null)
                {
                    return (bb.Min + bb.Max) / 2;
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        private string GetElementTypeName(Element element)
        {
            try
            {
                var typeId = element.GetTypeId();
                if (typeId != null && typeId != ElementId.InvalidElementId)
                {
                    var typeElem = _doc.GetElement(typeId);
                    if (typeElem != null)
                        return typeElem.Name;
                }

                if (element is FamilyInstance fi && fi.Symbol != null)
                {
                    return $"{fi.Symbol.FamilyName}: {fi.Symbol.Name}";
                }

                return element.Name ?? "Unknown Type";
            }
            catch
            {
                return "Unknown Type";
            }
        }

        private Level FindLevelByName(string levelName)
        {
            return new FilteredElementCollector(_doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));
        }

        #endregion
    }
}
