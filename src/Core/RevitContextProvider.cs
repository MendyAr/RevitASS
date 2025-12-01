using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace RevitGeminiChat
{
    /// <summary>
    /// Provides context information about the current Revit project
    /// </summary>
    public class RevitContextProvider
    {
        private readonly Document _document;
        private readonly UIDocument _uidoc;

        public RevitContextProvider(Document document, UIDocument uidoc = null)
        {
            _document = document ?? throw new ArgumentNullException(nameof(document));
            _uidoc = uidoc;
        }

        /// <summary>
        /// Gets detailed information about currently selected elements
        /// </summary>
        public string GetSelectedElementsContext()
        {
            if (_uidoc == null)
                return "";

            var selection = _uidoc.Selection;
            var selectedIds = selection.GetElementIds();

            if (selectedIds.Count == 0)
                return "";

            var context = new StringBuilder();
            context.AppendLine();
            context.AppendLine("=== SELECTED ELEMENTS ===");
            context.AppendLine($"Number of selected elements: {selectedIds.Count}");
            context.AppendLine();

            foreach (var id in selectedIds.Take(10)) // Limit to 10 elements
            {
                var element = _document.GetElement(id);
                if (element != null)
                {
                    context.AppendLine($"ELEMENT: {element.Name ?? "Unnamed"}");
                    context.AppendLine($"- ID: {id.Value}");
                    context.AppendLine($"- Category: {element.Category?.Name ?? "N/A"}");
                    context.AppendLine($"- Type: {element.GetType().Name}");

                    // Get element type if available
                    if (element is FamilyInstance fi && fi.Symbol != null)
                    {
                        context.AppendLine($"- Family: {fi.Symbol.FamilyName}");
                        context.AppendLine($"- Type Name: {fi.Symbol.Name}");
                    }

                    // Get level
                    var levelId = element.LevelId;
                    if (levelId != null && levelId != ElementId.InvalidElementId)
                    {
                        var level = _document.GetElement(levelId) as Level;
                        context.AppendLine($"- Level: {level?.Name ?? "N/A"}");
                    }

                    // Get key parameters
                    context.AppendLine("- Key Parameters:");
                    GetKeyParameters(element, context);

                    // Get location info
                    if (element.Location is LocationPoint lp)
                    {
                        var pt = lp.Point;
                        context.AppendLine($"- Location: ({pt.X:F2}, {pt.Y:F2}, {pt.Z:F2})");
                    }
                    else if (element.Location is LocationCurve lc)
                    {
                        var curve = lc.Curve;
                        context.AppendLine($"- Length: {curve.Length:F2} ft");
                    }

                    context.AppendLine();
                }
            }

            if (selectedIds.Count > 10)
            {
                context.AppendLine($"... and {selectedIds.Count - 10} more elements");
            }

            context.AppendLine("=== END SELECTED ELEMENTS ===");
            context.AppendLine();

            return context.ToString();
        }

        private void GetKeyParameters(Element element, StringBuilder context)
        {
            var importantParams = new[]
            {
                "Mark", "Comments", "Type Mark", "Width", "Height", "Length",
                "Structural Material", "Volume", "Area", "Thickness",
                "Top Constraint", "Base Constraint", "Top Offset", "Base Offset"
            };

            foreach (var paramName in importantParams)
            {
                var param = element.LookupParameter(paramName);
                if (param != null && param.HasValue)
                {
                    string value = GetParameterValue(param);
                    if (!string.IsNullOrEmpty(value))
                    {
                        context.AppendLine($"  • {paramName}: {value}");
                    }
                }
            }
        }

        private string GetParameterValue(Parameter param)
        {
            switch (param.StorageType)
            {
                case StorageType.Double:
                    return $"{param.AsDouble():F2}";
                case StorageType.Integer:
                    return param.AsInteger().ToString();
                case StorageType.String:
                    return param.AsString();
                case StorageType.ElementId:
                    var elemId = param.AsElementId();
                    if (elemId != null && elemId != ElementId.InvalidElementId)
                    {
                        var elem = _document.GetElement(elemId);
                        return elem?.Name ?? elemId.ToString();
                    }
                    return "";
                default:
                    return "";
            }
        }

        /// <summary>
        /// Generates a comprehensive context string about the current project
        /// </summary>
        public string GetProjectContext()
        {
            var context = new StringBuilder();

            context.AppendLine("=== REVIT PROJECT CONTEXT ===");
            context.AppendLine();

            // Basic project info
            context.AppendLine("PROJECT INFORMATION:");
            context.AppendLine($"- Project Name: {_document.Title}");
            context.AppendLine($"- Is Family: {_document.IsFamilyDocument}");
            context.AppendLine($"- Is Workshared: {_document.IsWorkshared}");
            context.AppendLine();

            // Element statistics
            context.AppendLine("ELEMENT COUNTS:");
            var elementCounts = GetElementCounts();
            foreach (var kvp in elementCounts.OrderByDescending(x => x.Value))
            {
                context.AppendLine($"- {kvp.Key}: {kvp.Value}");
            }
            context.AppendLine();

            // Levels
            context.AppendLine("LEVELS:");
            var levels = GetLevels();
            foreach (var level in levels)
            {
                context.AppendLine($"- {level.Name} (Elevation: {level.Elevation:F2} ft)");
            }
            context.AppendLine();

            // Views
            context.AppendLine("VIEWS:");
            var viewCounts = GetViewCounts();
            foreach (var kvp in viewCounts)
            {
                context.AppendLine($"- {kvp.Key}: {kvp.Value}");
            }
            context.AppendLine();

            context.AppendLine("=== END CONTEXT ===");
            context.AppendLine();

            return context.ToString();
        }

        /// <summary>
        /// Gets count of elements by category
        /// </summary>
        private Dictionary<string, int> GetElementCounts()
        {
            var counts = new Dictionary<string, int>();

            try
            {
                // Common categories to count
                var categoriesToCount = new[]
                {
                    BuiltInCategory.OST_Walls,
                    BuiltInCategory.OST_Floors,
                    BuiltInCategory.OST_Roofs,
                    BuiltInCategory.OST_Doors,
                    BuiltInCategory.OST_Windows,
                    BuiltInCategory.OST_StructuralColumns,
                    BuiltInCategory.OST_StructuralFraming,
                    BuiltInCategory.OST_Rooms,
                    BuiltInCategory.OST_Stairs,
                    BuiltInCategory.OST_MEPSpaces
                };

                foreach (var builtInCat in categoriesToCount)
                {
                    try
                    {
                        var category = Category.GetCategory(_document, builtInCat);
                        if (category != null)
                        {
                            var collector = new FilteredElementCollector(_document)
                                .OfCategoryId(category.Id)
                                .WhereElementIsNotElementType();

                            int count = collector.GetElementCount();
                            if (count > 0)
                            {
                                counts[category.Name] = count;
                            }
                        }
                    }
                    catch
                    {
                        // Category might not exist in this project
                    }
                }
            }
            catch (Exception ex)
            {
                counts["Error"] = 0;
            }

            return counts;
        }

        /// <summary>
        /// Gets list of levels in the project
        /// </summary>
        private List<LevelInfo> GetLevels()
        {
            var levels = new List<LevelInfo>();

            try
            {
                var collector = new FilteredElementCollector(_document)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation);

                foreach (var level in collector)
                {
                    levels.Add(new LevelInfo
                    {
                        Name = level.Name,
                        Elevation = level.Elevation
                    });
                }
            }
            catch (Exception ex)
            {
                // Handle error
            }

            return levels;
        }

        /// <summary>
        /// Gets count of views by type
        /// </summary>
        private Dictionary<string, int> GetViewCounts()
        {
            var counts = new Dictionary<string, int>();

            try
            {
                var views = new FilteredElementCollector(_document)
                    .OfClass(typeof(View))
                    .Cast<View>()
                    .Where(v => !v.IsTemplate)
                    .GroupBy(v => v.ViewType.ToString());

                foreach (var group in views)
                {
                    counts[group.Key] = group.Count();
                }
            }
            catch (Exception ex)
            {
                // Handle error
            }

            return counts;
        }

        private class LevelInfo
        {
            public string Name { get; set; }
            public double Elevation { get; set; }
        }

        // ===== FUNCTION CALLING QUERY METHODS =====

        /// <summary>
        /// Finds elements between two Grid lines on a specific level
        /// </summary>
        public string FindElementsBetweenGrids(string gridName1, string gridName2, string levelName = null, string categoryName = null)
        {
            try
            {
                // Find the two grids
                var grid1 = FindGridByName(gridName1);
                var grid2 = FindGridByName(gridName2);

                if (grid1 == null || grid2 == null)
                {
                    return $"Error: Could not find grids '{gridName1}' and/or '{gridName2}'";
                }

                // Get grid curves
                var curve1 = grid1.Curve;
                var curve2 = grid2.Curve;

                // Start building collector
                FilteredElementCollector collector = new FilteredElementCollector(_document);

                // Filter by category if specified
                if (!string.IsNullOrEmpty(categoryName))
                {
                    var category = FindCategoryByName(categoryName);
                    if (category != null)
                    {
                        collector = collector.OfCategoryId(category.Id);
                    }
                }
                else
                {
                    // Default to common structural/architectural categories
                    collector = collector.WhereElementIsNotElementType();
                }

                // Filter by level if specified
                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level != null)
                    {
                        collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                    }
                }

                // Get all elements and filter by location
                var elements = collector.ToElements();
                var foundElements = new List<Element>();

                foreach (var elem in elements)
                {
                    if (IsElementBetweenGrids(elem, curve1, curve2))
                    {
                        foundElements.Add(elem);
                    }
                }

                // Build result string
                return FormatElementsResult(foundElements, $"between grids {gridName1} and {gridName2}");
            }
            catch (Exception ex)
            {
                return $"Error searching between grids: {ex.Message}";
            }
        }

        /// <summary>
        /// Finds elements by category and optional level
        /// </summary>
        public string FindElementsByCategory(string categoryName, string levelName = null, int limit = 50)
        {
            try
            {
                var category = FindCategoryByName(categoryName);
                if (category == null)
                {
                    return $"Error: Category '{categoryName}' not found";
                }

                FilteredElementCollector collector = new FilteredElementCollector(_document)
                    .OfCategoryId(category.Id)
                    .WhereElementIsNotElementType();

                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level != null)
                    {
                        collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                    }
                }

                var elements = collector.ToElements().Take(limit).ToList();
                return FormatElementsResult(elements, $"in category {categoryName}");
            }
            catch (Exception ex)
            {
                return $"Error searching by category: {ex.Message}";
            }
        }

        /// <summary>
        /// Finds elements by level name
        /// </summary>
        public string FindElementsByLevel(string levelName, string categoryName = null, int limit = 50)
        {
            try
            {
                var level = FindLevelByName(levelName);
                if (level == null)
                {
                    return $"Error: Level '{levelName}' not found";
                }

                FilteredElementCollector collector = new FilteredElementCollector(_document)
                    .WherePasses(new ElementLevelFilter(level.Id));

                if (!string.IsNullOrEmpty(categoryName))
                {
                    var category = FindCategoryByName(categoryName);
                    if (category != null)
                    {
                        collector = collector.OfCategoryId(category.Id);
                    }
                }

                collector = collector.WhereElementIsNotElementType();

                var elements = collector.ToElements().Take(limit).ToList();
                return FormatElementsResult(elements, $"on level {levelName}");
            }
            catch (Exception ex)
            {
                return $"Error searching by level: {ex.Message}";
            }
        }

        /// <summary>
        /// Gets detailed information about a specific element by ID
        /// </summary>
        public string GetElementDetails(string elementId)
        {
            try
            {
                if (!long.TryParse(elementId, out long id))
                {
                    return "Error: Invalid element ID format";
                }

                var element = _document.GetElement(new ElementId(id));
                if (element == null)
                {
                    return $"Error: Element with ID {elementId} not found";
                }

                return FormatSingleElementDetails(element);
            }
            catch (Exception ex)
            {
                return $"Error getting element details: {ex.Message}";
            }
        }

        /// <summary>
        /// Lists all available grids in the project
        /// </summary>
        public string ListAllGrids()
        {
            try
            {
                var grids = new FilteredElementCollector(_document)
                    .OfClass(typeof(Grid))
                    .Cast<Grid>()
                    .OrderBy(g => g.Name)
                    .ToList();

                if (grids.Count == 0)
                {
                    return "No grids found in the project.";
                }

                var result = new StringBuilder();
                result.AppendLine($"Found {grids.Count} grids:");
                foreach (var grid in grids)
                {
                    result.AppendLine($"- {grid.Name} (ID: {grid.Id.Value})");
                }
                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error listing grids: {ex.Message}";
            }
        }

        /// <summary>
        /// Gets detailed floor information for a specific level,
        /// distinguishing between single floors and complex multi-region floors
        /// </summary>
        public string GetFloorsByLevel(string levelName, bool includeDetails = true)
        {
            try
            {
                // Find the level
                var level = FindLevelByName(levelName);
                if (level == null)
                {
                    return $"Error: Level '{levelName}' not found. Available levels: {GetAvailableLevelNames()}";
                }

                // Get all floors on this level
                var floors = new FilteredElementCollector(_document)
                    .OfClass(typeof(Floor))
                    .WherePasses(new ElementLevelFilter(level.Id))
                    .Cast<Floor>()
                    .ToList();

                if (floors.Count == 0)
                {
                    return $"No floors found on level '{levelName}'.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== FLOORS ON LEVEL '{levelName}' ===");
                result.AppendLine();

                double totalArea = 0;
                int singleFloorCount = 0;
                int complexFloorCount = 0;

                // Group floors by type
                var floorsByType = floors.GroupBy(f => GetFloorTypeName(f)).ToList();

                foreach (var typeGroup in floorsByType)
                {
                    result.AppendLine($"▶ Floor Type: {typeGroup.Key}");
                    result.AppendLine($"  Count: {typeGroup.Count()}");

                    double typeArea = 0;

                    foreach (var floor in typeGroup)
                    {
                        // Get floor area
                        double area = GetFloorArea(floor);
                        typeArea += area;
                        totalArea += area;

                        // Determine if this is a single floor or complex (multi-region) floor
                        int boundaryLoopCount = GetFloorBoundaryLoopCount(floor);
                        bool isComplexFloor = boundaryLoopCount > 1;

                        if (isComplexFloor)
                            complexFloorCount++;
                        else
                            singleFloorCount++;

                        if (includeDetails)
                        {
                            result.AppendLine();
                            result.AppendLine($"  • Floor ID: {floor.Id.Value}");
                            result.AppendLine($"    Area: {area:F2} m² ({area * 10.764:F2} ft²)");
                            result.AppendLine($"    Complexity: {(isComplexFloor ? $"COMPLEX ({boundaryLoopCount} regions/openings)" : "SINGLE (simple boundary)")}");

                            // Get additional parameters
                            var thickness = floor.LookupParameter("Thickness");
                            if (thickness != null && thickness.HasValue)
                            {
                                result.AppendLine($"    Thickness: {thickness.AsDouble() * 304.8:F0} mm");
                            }

                            var volume = floor.LookupParameter("Volume");
                            if (volume != null && volume.HasValue)
                            {
                                result.AppendLine($"    Volume: {volume.AsDouble() * 0.0283168:F2} m³");
                            }

                            // Get structural info
                            var structural = floor.LookupParameter("Structural");
                            if (structural != null && structural.HasValue)
                            {
                                result.AppendLine($"    Structural: {(structural.AsInteger() == 1 ? "Yes" : "No")}");
                            }
                        }
                    }

                    result.AppendLine($"  Subtotal Area: {typeArea:F2} m²");
                    result.AppendLine();
                }

                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total Floors: {floors.Count}");
                result.AppendLine($"  - Simple Floors (single boundary): {singleFloorCount}");
                result.AppendLine($"  - Complex Floors (multi-region/openings): {complexFloorCount}");
                result.AppendLine($"Total Floor Area: {totalArea:F2} m² ({totalArea * 10.764:F2} ft²)");

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error getting floors by level: {ex.Message}";
            }
        }

        private string GetFloorTypeName(Floor floor)
        {
            try
            {
                var floorType = _document.GetElement(floor.GetTypeId()) as FloorType;
                return floorType?.Name ?? "Unknown Type";
            }
            catch
            {
                return "Unknown Type";
            }
        }

        private double GetFloorArea(Floor floor)
        {
            try
            {
                // Try to get area parameter
                var areaParam = floor.LookupParameter("Area");
                if (areaParam != null && areaParam.HasValue)
                {
                    // Convert from sq ft to sq meters
                    return areaParam.AsDouble() * 0.092903;
                }

                // Fallback: calculate from geometry
                var geomOptions = new Options();
                var geomElem = floor.get_Geometry(geomOptions);
                if (geomElem != null)
                {
                    double totalArea = 0;
                    foreach (var geomObj in geomElem)
                    {
                        if (geomObj is Solid solid && solid.Volume > 0)
                        {
                            foreach (Face face in solid.Faces)
                            {
                                if (face is PlanarFace pf)
                                {
                                    // Get top face (normal pointing up)
                                    if (Math.Abs(pf.FaceNormal.Z - 1) < 0.01)
                                    {
                                        totalArea += pf.Area * 0.092903; // Convert to m²
                                    }
                                }
                            }
                        }
                    }
                    if (totalArea > 0) return totalArea;
                }

                return 0;
            }
            catch
            {
                return 0;
            }
        }

        private int GetFloorBoundaryLoopCount(Floor floor)
        {
            try
            {
                // Get the floor sketch to determine boundary complexity
                var sketch = _document.GetElement(floor.SketchId) as Sketch;
                if (sketch != null)
                {
                    var profile = sketch.Profile;
                    return profile.Size;
                }

                // Alternative: use geometry to count faces
                var geomOptions = new Options();
                var geomElem = floor.get_Geometry(geomOptions);
                if (geomElem != null)
                {
                    foreach (var geomObj in geomElem)
                    {
                        if (geomObj is Solid solid && solid.Volume > 0)
                        {
                            // Count top faces
                            int topFaceCount = 0;
                            foreach (Face face in solid.Faces)
                            {
                                if (face is PlanarFace pf && Math.Abs(pf.FaceNormal.Z - 1) < 0.01)
                                {
                                    // Count edge loops on this face
                                    return face.EdgeLoops.Size;
                                }
                            }
                        }
                    }
                }

                return 1; // Default to single
            }
            catch
            {
                return 1;
            }
        }

        private string GetAvailableLevelNames()
        {
            try
            {
                var levels = new FilteredElementCollector(_document)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation)
                    .Select(l => l.Name);

                return string.Join(", ", levels);
            }
            catch
            {
                return "Unable to get levels";
            }
        }

        /// <summary>
        /// Gets walls filtered by function type (architectural vs structural)
        /// </summary>
        public string GetWallsByType(string wallFunction, string levelName = null, bool includeDetails = true)
        {
            try
            {
                // Get all walls
                FilteredElementCollector collector = new FilteredElementCollector(_document)
                    .OfClass(typeof(Wall));

                // Filter by level if specified
                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level != null)
                    {
                        collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                    }
                }

                var allWalls = collector.Cast<Wall>().ToList();

                if (allWalls.Count == 0)
                {
                    return levelName != null
                        ? $"No walls found on level '{levelName}'."
                        : "No walls found in the project.";
                }

                // Categorize walls by function
                var architecturalWalls = new List<Wall>();
                var structuralWalls = new List<Wall>();

                foreach (var wall in allWalls)
                {
                    bool isStructural = IsStructuralWall(wall);
                    if (isStructural)
                        structuralWalls.Add(wall);
                    else
                        architecturalWalls.Add(wall);
                }

                var result = new StringBuilder();
                string levelInfo = levelName != null ? $" on level '{levelName}'" : "";

                // Filter based on requested type
                List<Wall> wallsToShow;
                switch (wallFunction.ToLower())
                {
                    case "architectural":
                        wallsToShow = architecturalWalls;
                        result.AppendLine($"=== ARCHITECTURAL WALLS{levelInfo} ===");
                        result.AppendLine($"Total Architectural Walls: {architecturalWalls.Count}");
                        break;

                    case "structural":
                        wallsToShow = structuralWalls;
                        result.AppendLine($"=== STRUCTURAL WALLS{levelInfo} ===");
                        result.AppendLine($"Total Structural Walls: {structuralWalls.Count}");
                        break;

                    default: // "all"
                        wallsToShow = allWalls;
                        result.AppendLine($"=== ALL WALLS{levelInfo} ===");
                        result.AppendLine($"Total Walls: {allWalls.Count}");
                        result.AppendLine($"  - Architectural (non-structural): {architecturalWalls.Count}");
                        result.AppendLine($"  - Structural (load-bearing): {structuralWalls.Count}");
                        break;
                }

                result.AppendLine();

                if (includeDetails && wallsToShow.Count > 0)
                {
                    // Group by wall type
                    var wallsByType = wallsToShow
                        .GroupBy(w => GetWallTypeName(w))
                        .OrderByDescending(g => g.Count())
                        .ToList();

                    result.AppendLine("BREAKDOWN BY WALL TYPE:");
                    result.AppendLine();

                    foreach (var typeGroup in wallsByType)
                    {
                        var firstWall = typeGroup.First();
                        bool isStructural = IsStructuralWall(firstWall);
                        string functionLabel = isStructural ? "[STRUCTURAL]" : "[ARCHITECTURAL]";

                        result.AppendLine($"▶ {typeGroup.Key} {functionLabel}");
                        result.AppendLine($"  Count: {typeGroup.Count()}");

                        // Calculate total length
                        double totalLength = 0;
                        foreach (var wall in typeGroup)
                        {
                            if (wall.Location is LocationCurve lc)
                            {
                                totalLength += lc.Curve.Length;
                            }
                        }
                        result.AppendLine($"  Total Length: {totalLength * 0.3048:F2} m ({totalLength:F2} ft)");

                        // Get sample IDs (first 5)
                        var sampleIds = typeGroup.Take(5).Select(w => w.Id.Value.ToString());
                        result.AppendLine($"  Sample IDs: {string.Join(", ", sampleIds)}");

                        result.AppendLine();
                    }
                }

                // Summary
                result.AppendLine("=== SUMMARY ===");
                if (wallFunction.ToLower() == "all")
                {
                    result.AppendLine($"Use 'architectural' to get only non-structural walls ({architecturalWalls.Count})");
                    result.AppendLine($"Use 'structural' to get only load-bearing walls ({structuralWalls.Count})");
                }
                else
                {
                    result.AppendLine($"Showing {wallsToShow.Count} {wallFunction} walls");
                    result.AppendLine($"(Other type: {(wallFunction.ToLower() == "architectural" ? structuralWalls.Count + " structural" : architecturalWalls.Count + " architectural")})");
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error getting walls by type: {ex.Message}";
            }
        }

        private bool IsStructuralWall(Wall wall)
        {
            try
            {
                // Method 1: Check the Structural parameter
                var structuralParam = wall.get_Parameter(BuiltInParameter.WALL_STRUCTURAL_SIGNIFICANT);
                if (structuralParam != null && structuralParam.HasValue)
                {
                    return structuralParam.AsInteger() == 1;
                }

                // Method 2: Check wall type's Function parameter
                var wallType = _document.GetElement(wall.GetTypeId()) as WallType;
                if (wallType != null)
                {
                    var functionParam = wallType.get_Parameter(BuiltInParameter.FUNCTION_PARAM);
                    if (functionParam != null && functionParam.HasValue)
                    {
                        // WallFunction enum: 0=Interior, 1=Exterior, 2=Foundation, 3=Retaining, 4=Soffit, 5=Core-shaft
                        // Structural walls typically have function values 2 (Foundation), 3 (Retaining)
                        // or are marked as structural
                        int function = functionParam.AsInteger();
                        if (function == 2 || function == 3) // Foundation or Retaining
                            return true;
                    }

                    // Method 3: Check if wall type name contains structural keywords
                    string typeName = wallType.Name.ToLower();
                    if (typeName.Contains("בטון") || typeName.Contains("concrete") ||
                        typeName.Contains("structural") || typeName.Contains("קונסטרוקטי") ||
                        typeName.Contains("bearing") || typeName.Contains("נושא") ||
                        typeName.Contains("foundation") || typeName.Contains("יסוד") ||
                        typeName.Contains("retaining") || typeName.Contains("תומכ"))
                    {
                        return true;
                    }
                }

                // Method 4: Check Structural Usage parameter
                var structUsageParam = wall.get_Parameter(BuiltInParameter.WALL_STRUCTURAL_USAGE_PARAM);
                if (structUsageParam != null && structUsageParam.HasValue)
                {
                    // Non-bearing = 0, Bearing = 1, Shear = 2, Structural combined = 3
                    int usage = structUsageParam.AsInteger();
                    return usage > 0;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        private string GetWallTypeName(Wall wall)
        {
            try
            {
                var wallType = _document.GetElement(wall.GetTypeId()) as WallType;
                return wallType?.Name ?? "Unknown Type";
            }
            catch
            {
                return "Unknown Type";
            }
        }

        // ===== HELPER METHODS =====

        private Grid FindGridByName(string gridName)
        {
            return new FilteredElementCollector(_document)
                .OfClass(typeof(Grid))
                .Cast<Grid>()
                .FirstOrDefault(g => g.Name.Equals(gridName, StringComparison.OrdinalIgnoreCase));
        }

        private Level FindLevelByName(string levelName)
        {
            return new FilteredElementCollector(_document)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));
        }

        private Category FindCategoryByName(string categoryName)
        {
            // Try to find category by name
            var categories = _document.Settings.Categories;
            foreach (Category cat in categories)
            {
                if (cat.Name.Equals(categoryName, StringComparison.OrdinalIgnoreCase))
                {
                    return cat;
                }
            }
            return null;
        }

        private bool IsElementBetweenGrids(Element element, Curve grid1Curve, Curve grid2Curve)
        {
            try
            {
                // Get element location
                XYZ point = null;

                if (element.Location is LocationPoint lp)
                {
                    point = lp.Point;
                }
                else if (element.Location is LocationCurve lc)
                {
                    // Use midpoint of curve
                    point = (lc.Curve.GetEndPoint(0) + lc.Curve.GetEndPoint(1)) / 2;
                }
                else
                {
                    // Try to get bounding box center
                    var bbox = element.get_BoundingBox(null);
                    if (bbox != null)
                    {
                        point = (bbox.Min + bbox.Max) / 2;
                    }
                }

                if (point == null)
                    return false;

                // Project point onto both grid lines
                var param1 = grid1Curve.Project(point);
                var param2 = grid2Curve.Project(point);

                if (param1 == null || param2 == null)
                    return false;

                var projectedPoint1 = param1.XYZPoint;
                var projectedPoint2 = param2.XYZPoint;

                // Calculate distances
                double dist1 = point.DistanceTo(projectedPoint1);
                double dist2 = point.DistanceTo(projectedPoint2);
                double gridDistance = projectedPoint1.DistanceTo(projectedPoint2);

                // Element is "between" if it's reasonably close to both grids
                // and the sum of distances is approximately equal to grid distance
                const double tolerance = 5.0; // 5 feet tolerance
                return (dist1 + dist2) <= (gridDistance + tolerance);
            }
            catch
            {
                return false;
            }
        }

        private string FormatElementsResult(List<Element> elements, string context)
        {
            if (elements.Count == 0)
            {
                return $"No elements found {context}.";
            }

            var result = new StringBuilder();
            result.AppendLine($"Found {elements.Count} element(s) {context}:");
            result.AppendLine();

            foreach (var elem in elements.Take(20))
            {
                result.AppendLine($"• {elem.Name ?? "Unnamed"} (ID: {elem.Id.Value})");
                result.AppendLine($"  Category: {elem.Category?.Name ?? "N/A"}");
                result.AppendLine($"  Type: {elem.GetType().Name}");

                if (elem is FamilyInstance fi && fi.Symbol != null)
                {
                    result.AppendLine($"  Family: {fi.Symbol.FamilyName}");
                }

                var levelId = elem.LevelId;
                if (levelId != null && levelId != ElementId.InvalidElementId)
                {
                    var level = _document.GetElement(levelId) as Level;
                    result.AppendLine($"  Level: {level?.Name ?? "N/A"}");
                }

                result.AppendLine();
            }

            if (elements.Count > 20)
            {
                result.AppendLine($"... and {elements.Count - 20} more elements");
            }

            return result.ToString();
        }

        private string FormatSingleElementDetails(Element element)
        {
            var result = new StringBuilder();
            result.AppendLine($"=== ELEMENT DETAILS ===");
            result.AppendLine($"Name: {element.Name ?? "Unnamed"}");
            result.AppendLine($"ID: {element.Id.Value}");
            result.AppendLine($"Category: {element.Category?.Name ?? "N/A"}");
            result.AppendLine($"Type: {element.GetType().Name}");
            result.AppendLine();

            if (element is FamilyInstance fi && fi.Symbol != null)
            {
                result.AppendLine($"Family: {fi.Symbol.FamilyName}");
                result.AppendLine($"Type Name: {fi.Symbol.Name}");
                result.AppendLine();
            }

            var levelId = element.LevelId;
            if (levelId != null && levelId != ElementId.InvalidElementId)
            {
                var level = _document.GetElement(levelId) as Level;
                result.AppendLine($"Level: {level?.Name ?? "N/A"}");
            }

            result.AppendLine();
            result.AppendLine("Parameters:");
            GetKeyParameters(element, result);

            if (element.Location is LocationPoint lp)
            {
                var pt = lp.Point;
                result.AppendLine();
                result.AppendLine($"Location: ({pt.X:F2}, {pt.Y:F2}, {pt.Z:F2})");
            }
            else if (element.Location is LocationCurve lc)
            {
                var curve = lc.Curve;
                result.AppendLine();
                result.AppendLine($"Length: {curve.Length:F2} ft");
                result.AppendLine($"Start: ({curve.GetEndPoint(0).X:F2}, {curve.GetEndPoint(0).Y:F2}, {curve.GetEndPoint(0).Z:F2})");
                result.AppendLine($"End: ({curve.GetEndPoint(1).X:F2}, {curve.GetEndPoint(1).Y:F2}, {curve.GetEndPoint(1).Z:F2})");
            }

            return result.ToString();
        }

        /// <summary>
        /// Lists all levels in the project with their elevations
        /// </summary>
        public string ListAllLevels()
        {
            try
            {
                var levels = new FilteredElementCollector(_document)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation)
                    .ToList();

                if (levels.Count == 0)
                {
                    return "No levels found in the project.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== LEVELS IN PROJECT ===");
                result.AppendLine($"Total Levels: {levels.Count}");
                result.AppendLine();

                foreach (var level in levels)
                {
                    double elevationMm = level.Elevation * 304.8;
                    double elevationM = elevationMm / 1000;
                    result.AppendLine($"• {level.Name}");
                    result.AppendLine($"  ID: {level.Id.Value}");
                    result.AppendLine($"  Elevation: {elevationMm:F0}mm ({elevationM:F2}m)");
                    result.AppendLine();
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error listing levels: {ex.Message}";
            }
        }

        /// <summary>
        /// Gets overall statistics about the Revit project
        /// </summary>
        public string GetProjectStatistics(bool includeByLevel = false)
        {
            try
            {
                var result = new StringBuilder();
                result.AppendLine($"=== PROJECT STATISTICS ===");
                result.AppendLine($"Project: {_document.Title}");
                result.AppendLine();

                // Define categories to count
                var categoriesToCount = new Dictionary<BuiltInCategory, string>
                {
                    { BuiltInCategory.OST_Walls, "Walls" },
                    { BuiltInCategory.OST_Doors, "Doors" },
                    { BuiltInCategory.OST_Windows, "Windows" },
                    { BuiltInCategory.OST_Floors, "Floors" },
                    { BuiltInCategory.OST_Ceilings, "Ceilings" },
                    { BuiltInCategory.OST_Roofs, "Roofs" },
                    { BuiltInCategory.OST_Rooms, "Rooms" },
                    { BuiltInCategory.OST_StructuralColumns, "Structural Columns" },
                    { BuiltInCategory.OST_StructuralFraming, "Structural Framing (Beams)" },
                    { BuiltInCategory.OST_StructuralFoundation, "Structural Foundations" },
                    { BuiltInCategory.OST_Stairs, "Stairs" },
                    { BuiltInCategory.OST_Railings, "Railings" },
                    { BuiltInCategory.OST_Furniture, "Furniture" },
                    { BuiltInCategory.OST_Planting, "Planting" },
                    { BuiltInCategory.OST_Parking, "Parking" }
                };

                result.AppendLine("ELEMENT COUNTS:");

                int totalElements = 0;
                foreach (var kvp in categoriesToCount)
                {
                    try
                    {
                        var count = new FilteredElementCollector(_document)
                            .OfCategory(kvp.Key)
                            .WhereElementIsNotElementType()
                            .GetElementCount();

                        if (count > 0)
                        {
                            result.AppendLine($"  • {kvp.Value}: {count}");
                            totalElements += count;
                        }
                    }
                    catch
                    {
                        // Category might not exist
                    }
                }

                result.AppendLine();
                result.AppendLine($"Total Counted Elements: {totalElements}");

                // Get levels
                var levels = new FilteredElementCollector(_document)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation)
                    .ToList();

                result.AppendLine();
                result.AppendLine($"LEVELS: {levels.Count}");
                foreach (var level in levels)
                {
                    double elevationM = level.Elevation * 0.3048;
                    result.AppendLine($"  • {level.Name} ({elevationM:F2}m)");
                }

                // Get grids
                var grids = new FilteredElementCollector(_document)
                    .OfClass(typeof(Grid))
                    .GetElementCount();

                result.AppendLine();
                result.AppendLine($"GRIDS: {grids}");

                // Include breakdown by level if requested
                if (includeByLevel && levels.Count > 0)
                {
                    result.AppendLine();
                    result.AppendLine("BREAKDOWN BY LEVEL:");

                    foreach (var level in levels)
                    {
                        result.AppendLine();
                        result.AppendLine($"▶ {level.Name}:");

                        foreach (var kvp in categoriesToCount)
                        {
                            try
                            {
                                var count = new FilteredElementCollector(_document)
                                    .OfCategory(kvp.Key)
                                    .WhereElementIsNotElementType()
                                    .WherePasses(new ElementLevelFilter(level.Id))
                                    .GetElementCount();

                                if (count > 0)
                                {
                                    result.AppendLine($"    {kvp.Value}: {count}");
                                }
                            }
                            catch
                            {
                                // Category might not support level filter
                            }
                        }
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error getting project statistics: {ex.Message}";
            }
        }

        /// <summary>
        /// Lists all wall types available in the project
        /// </summary>
        public string ListAllWallTypes()
        {
            try
            {
                var wallTypes = new FilteredElementCollector(_document)
                    .OfClass(typeof(WallType))
                    .Cast<WallType>()
                    .OrderBy(wt => wt.Name)
                    .ToList();

                if (wallTypes.Count == 0)
                {
                    return "No wall types found in the project.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== WALL TYPES IN PROJECT ===");
                result.AppendLine($"Total Wall Types: {wallTypes.Count}");
                result.AppendLine();

                // Group by wall kind
                var basicWalls = wallTypes.Where(wt => wt.Kind == WallKind.Basic).ToList();
                var curtainWalls = wallTypes.Where(wt => wt.Kind == WallKind.Curtain).ToList();
                var stackedWalls = wallTypes.Where(wt => wt.Kind == WallKind.Stacked).ToList();

                if (basicWalls.Count > 0)
                {
                    result.AppendLine($"▶ Basic Walls ({basicWalls.Count}):");
                    foreach (var wt in basicWalls)
                    {
                        var widthParam = wt.get_Parameter(BuiltInParameter.WALL_ATTR_WIDTH_PARAM);
                        string width = widthParam != null ? $" - Width: {widthParam.AsDouble() * 304.8:F0}mm" : "";
                        result.AppendLine($"  • {wt.Name}{width}");
                    }
                    result.AppendLine();
                }

                if (curtainWalls.Count > 0)
                {
                    result.AppendLine($"▶ Curtain Walls ({curtainWalls.Count}):");
                    foreach (var wt in curtainWalls)
                    {
                        result.AppendLine($"  • {wt.Name}");
                    }
                    result.AppendLine();
                }

                if (stackedWalls.Count > 0)
                {
                    result.AppendLine($"▶ Stacked Walls ({stackedWalls.Count}):");
                    foreach (var wt in stackedWalls)
                    {
                        result.AppendLine($"  • {wt.Name}");
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error listing wall types: {ex.Message}";
            }
        }

        /// <summary>
        /// Lists all door types (families) available in the project
        /// </summary>
        public string ListAllDoorTypes()
        {
            try
            {
                var doorTypes = new FilteredElementCollector(_document)
                    .OfClass(typeof(FamilySymbol))
                    .OfCategory(BuiltInCategory.OST_Doors)
                    .Cast<FamilySymbol>()
                    .OrderBy(fs => fs.FamilyName)
                    .ThenBy(fs => fs.Name)
                    .ToList();

                if (doorTypes.Count == 0)
                {
                    return "No door types found in the project.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== DOOR TYPES IN PROJECT ===");
                result.AppendLine($"Total Door Types: {doorTypes.Count}");
                result.AppendLine();

                // Group by family
                var groupedByFamily = doorTypes.GroupBy(dt => dt.FamilyName);

                foreach (var family in groupedByFamily)
                {
                    result.AppendLine($"▶ Family: {family.Key}");
                    foreach (var type in family)
                    {
                        // Get dimensions if available
                        var widthParam = type.LookupParameter("Width") ?? type.LookupParameter("Rough Width");
                        var heightParam = type.LookupParameter("Height") ?? type.LookupParameter("Rough Height");

                        string dimensions = "";
                        if (widthParam != null && heightParam != null)
                        {
                            double width = widthParam.AsDouble() * 304.8;
                            double height = heightParam.AsDouble() * 304.8;
                            dimensions = $" ({width:F0}×{height:F0}mm)";
                        }

                        result.AppendLine($"  • {type.Name}{dimensions}");
                    }
                    result.AppendLine();
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error listing door types: {ex.Message}";
            }
        }

        /// <summary>
        /// Lists all window types (families) available in the project
        /// </summary>
        public string ListAllWindowTypes()
        {
            try
            {
                var windowTypes = new FilteredElementCollector(_document)
                    .OfClass(typeof(FamilySymbol))
                    .OfCategory(BuiltInCategory.OST_Windows)
                    .Cast<FamilySymbol>()
                    .OrderBy(fs => fs.FamilyName)
                    .ThenBy(fs => fs.Name)
                    .ToList();

                if (windowTypes.Count == 0)
                {
                    return "No window types found in the project.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== WINDOW TYPES IN PROJECT ===");
                result.AppendLine($"Total Window Types: {windowTypes.Count}");
                result.AppendLine();

                // Group by family
                var groupedByFamily = windowTypes.GroupBy(wt => wt.FamilyName);

                foreach (var family in groupedByFamily)
                {
                    result.AppendLine($"▶ Family: {family.Key}");
                    foreach (var type in family)
                    {
                        // Get dimensions if available
                        var widthParam = type.LookupParameter("Width") ?? type.LookupParameter("Rough Width");
                        var heightParam = type.LookupParameter("Height") ?? type.LookupParameter("Rough Height");

                        string dimensions = "";
                        if (widthParam != null && heightParam != null)
                        {
                            double width = widthParam.AsDouble() * 304.8;
                            double height = heightParam.AsDouble() * 304.8;
                            dimensions = $" ({width:F0}×{height:F0}mm)";
                        }

                        result.AppendLine($"  • {type.Name}{dimensions}");
                    }
                    result.AppendLine();
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error listing window types: {ex.Message}";
            }
        }
    }
}
