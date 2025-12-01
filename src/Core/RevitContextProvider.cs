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
        /// Calculates the total volume of elements by category
        /// Supports: Columns, Floors, Walls, Beams (Structural Framing)
        /// </summary>
        public string CalculateElementVolume(string categoryName, string levelName = null, string wallFunction = null, bool includeDetails = true)
        {
            try
            {
                var result = new StringBuilder();
                string levelInfo = !string.IsNullOrEmpty(levelName) ? $" on level '{levelName}'" : "";

                // Normalize category name
                BuiltInCategory builtInCategory;
                string displayCategoryName;

                switch (categoryName.ToLower())
                {
                    case "columns":
                    case "structural columns":
                    case "עמודים":
                        builtInCategory = BuiltInCategory.OST_StructuralColumns;
                        displayCategoryName = "Structural Columns (עמודים)";
                        break;

                    case "floors":
                    case "רצפות":
                        builtInCategory = BuiltInCategory.OST_Floors;
                        displayCategoryName = "Floors (רצפות)";
                        break;

                    case "walls":
                    case "קירות":
                        builtInCategory = BuiltInCategory.OST_Walls;
                        displayCategoryName = "Walls (קירות)";
                        break;

                    case "beams":
                    case "structural framing":
                    case "קורות":
                        builtInCategory = BuiltInCategory.OST_StructuralFraming;
                        displayCategoryName = "Structural Framing/Beams (קורות)";
                        break;

                    default:
                        return $"Error: Unsupported category '{categoryName}'. Supported categories: Columns, Floors, Walls, Beams/Structural Framing";
                }

                result.AppendLine($"=== VOLUME CALCULATION: {displayCategoryName}{levelInfo} ===");
                result.AppendLine();

                // Build collector
                FilteredElementCollector collector = new FilteredElementCollector(_document)
                    .OfCategory(builtInCategory)
                    .WhereElementIsNotElementType();

                // Filter by level if specified
                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level == null)
                    {
                        return $"Error: Level '{levelName}' not found. Available levels: {GetAvailableLevelNames()}";
                    }
                    collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                }

                var elements = collector.ToElements();

                if (elements.Count == 0)
                {
                    return $"No {displayCategoryName} found{levelInfo}.";
                }

                // For walls, filter by function type if specified
                if (builtInCategory == BuiltInCategory.OST_Walls && !string.IsNullOrEmpty(wallFunction))
                {
                    var filteredWalls = new List<Element>();
                    foreach (var elem in elements)
                    {
                        if (elem is Wall wall)
                        {
                            bool isStructural = IsStructuralWall(wall);
                            bool include = wallFunction.ToLower() switch
                            {
                                "structural" => isStructural,
                                "architectural" => !isStructural,
                                _ => true // "all" or unspecified
                            };
                            if (include)
                                filteredWalls.Add(elem);
                        }
                    }
                    elements = filteredWalls;

                    if (elements.Count == 0)
                    {
                        return $"No {wallFunction} walls found{levelInfo}.";
                    }

                    result.AppendLine($"Filter: {wallFunction} walls only");
                    result.AppendLine();
                }

                // Calculate volumes
                double totalVolumeCubicFeet = 0;
                int elementsWithVolume = 0;
                int elementsWithoutVolume = 0;
                var volumeByType = new Dictionary<string, (double volume, int count)>();

                foreach (var elem in elements)
                {
                    double elementVolume = GetElementVolume(elem);

                    if (elementVolume > 0)
                    {
                        totalVolumeCubicFeet += elementVolume;
                        elementsWithVolume++;

                        // Group by type
                        string typeName = GetElementTypeName(elem);
                        if (volumeByType.ContainsKey(typeName))
                        {
                            var (vol, cnt) = volumeByType[typeName];
                            volumeByType[typeName] = (vol + elementVolume, cnt + 1);
                        }
                        else
                        {
                            volumeByType[typeName] = (elementVolume, 1);
                        }
                    }
                    else
                    {
                        elementsWithoutVolume++;
                    }
                }

                // Convert to metric
                double totalVolumeCubicMeters = totalVolumeCubicFeet * 0.0283168;

                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total Elements: {elements.Count}");
                result.AppendLine($"Elements with Volume Data: {elementsWithVolume}");
                if (elementsWithoutVolume > 0)
                {
                    result.AppendLine($"Elements without Volume Data: {elementsWithoutVolume}");
                }
                result.AppendLine();
                result.AppendLine($"📊 TOTAL VOLUME: {totalVolumeCubicMeters:F3} m³ ({totalVolumeCubicFeet:F2} ft³)");
                result.AppendLine();

                // Detailed breakdown by type
                if (includeDetails && volumeByType.Count > 0)
                {
                    result.AppendLine("=== BREAKDOWN BY TYPE ===");
                    result.AppendLine();

                    foreach (var kvp in volumeByType.OrderByDescending(x => x.Value.volume))
                    {
                        double typeVolumeCubicMeters = kvp.Value.volume * 0.0283168;
                        double percentage = (kvp.Value.volume / totalVolumeCubicFeet) * 100;

                        result.AppendLine($"▶ {kvp.Key}");
                        result.AppendLine($"  Count: {kvp.Value.count}");
                        result.AppendLine($"  Volume: {typeVolumeCubicMeters:F3} m³ ({percentage:F1}%)");
                        result.AppendLine();
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error calculating volume: {ex.Message}";
            }
        }

        /// <summary>
        /// Gets the volume of an element from its Volume parameter or geometry
        /// </summary>
        private double GetElementVolume(Element element)
        {
            try
            {
                // Method 1: Try to get Volume parameter directly
                var volumeParam = element.LookupParameter("Volume");
                if (volumeParam != null && volumeParam.HasValue)
                {
                    return volumeParam.AsDouble(); // Returns in cubic feet
                }

                // Method 2: Try built-in parameter
                var builtInVolumeParam = element.get_Parameter(BuiltInParameter.HOST_VOLUME_COMPUTED);
                if (builtInVolumeParam != null && builtInVolumeParam.HasValue)
                {
                    return builtInVolumeParam.AsDouble();
                }

                // Method 3: Calculate from geometry
                var geomOptions = new Options();
                geomOptions.ComputeReferences = false;
                geomOptions.DetailLevel = ViewDetailLevel.Coarse;

                var geomElem = element.get_Geometry(geomOptions);
                if (geomElem != null)
                {
                    double totalVolume = 0;
                    foreach (var geomObj in geomElem)
                    {
                        if (geomObj is Solid solid && solid.Volume > 0)
                        {
                            totalVolume += solid.Volume;
                        }
                        else if (geomObj is GeometryInstance geomInst)
                        {
                            var instanceGeom = geomInst.GetInstanceGeometry();
                            foreach (var instGeomObj in instanceGeom)
                            {
                                if (instGeomObj is Solid instSolid && instSolid.Volume > 0)
                                {
                                    totalVolume += instSolid.Volume;
                                }
                            }
                        }
                    }
                    if (totalVolume > 0)
                        return totalVolume;
                }

                return 0;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// Finds overlapping/duplicate elements at the same location (clash detection)
        /// </summary>
        public string FindOverlappingElements(string categoryName, string levelName = null, double toleranceMm = 10)
        {
            try
            {
                var result = new StringBuilder();
                double toleranceFeet = toleranceMm / 304.8; // Convert mm to feet
                string levelInfo = !string.IsNullOrEmpty(levelName) ? $" on level '{levelName}'" : "";

                var overlaps = new List<(Element elem1, Element elem2, string overlapType, double distance)>();

                // Determine which categories to check
                var categoriesToCheck = new List<BuiltInCategory>();
                switch (categoryName.ToLower())
                {
                    case "columns":
                    case "עמודים":
                        categoriesToCheck.Add(BuiltInCategory.OST_StructuralColumns);
                        break;
                    case "walls":
                    case "קירות":
                        categoriesToCheck.Add(BuiltInCategory.OST_Walls);
                        break;
                    case "beams":
                    case "קורות":
                        categoriesToCheck.Add(BuiltInCategory.OST_StructuralFraming);
                        break;
                    case "floors":
                    case "רצפות":
                        categoriesToCheck.Add(BuiltInCategory.OST_Floors);
                        break;
                    case "all":
                    case "הכל":
                        categoriesToCheck.Add(BuiltInCategory.OST_StructuralColumns);
                        categoriesToCheck.Add(BuiltInCategory.OST_Walls);
                        categoriesToCheck.Add(BuiltInCategory.OST_StructuralFraming);
                        categoriesToCheck.Add(BuiltInCategory.OST_Floors);
                        break;
                    default:
                        return $"Error: Unsupported category '{categoryName}'. Use: Columns, Walls, Beams, Floors, or All";
                }

                result.AppendLine($"=== OVERLAP/DUPLICATE DETECTION{levelInfo} ===");
                result.AppendLine($"Tolerance: {toleranceMm}mm");
                result.AppendLine();

                foreach (var category in categoriesToCheck)
                {
                    var categoryOverlaps = FindOverlapsInCategory(category, levelName, toleranceFeet);
                    overlaps.AddRange(categoryOverlaps);
                }

                if (overlaps.Count == 0)
                {
                    result.AppendLine("✅ No overlapping or duplicate elements found!");
                    return result.ToString();
                }

                result.AppendLine($"⚠️ Found {overlaps.Count} potential overlap(s)/duplicate(s):");
                result.AppendLine();

                // Group by category
                var groupedByCategory = overlaps.GroupBy(o => o.elem1.Category?.Name ?? "Unknown");

                foreach (var categoryGroup in groupedByCategory)
                {
                    result.AppendLine($"▶ {categoryGroup.Key}: {categoryGroup.Count()} overlap(s)");
                    result.AppendLine();

                    int count = 0;
                    foreach (var overlap in categoryGroup)
                    {
                        count++;
                        if (count > 10)
                        {
                            result.AppendLine($"  ... and {categoryGroup.Count() - 10} more");
                            break;
                        }

                        result.AppendLine($"  {count}. {overlap.overlapType}");
                        result.AppendLine($"     Element 1: ID {overlap.elem1.Id.Value} - {GetElementTypeName(overlap.elem1)}");
                        result.AppendLine($"     Element 2: ID {overlap.elem2.Id.Value} - {GetElementTypeName(overlap.elem2)}");
                        result.AppendLine($"     Distance: {overlap.distance * 304.8:F1}mm");
                        result.AppendLine();
                    }
                }

                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total overlaps found: {overlaps.Count}");
                result.AppendLine();
                result.AppendLine("💡 To fix: Review element IDs above and delete duplicates or move overlapping elements.");

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error finding overlaps: {ex.Message}";
            }
        }

        private List<(Element, Element, string, double)> FindOverlapsInCategory(BuiltInCategory category, string levelName, double toleranceFeet)
        {
            var overlaps = new List<(Element, Element, string, double)>();

            try
            {
                FilteredElementCollector collector = new FilteredElementCollector(_document)
                    .OfCategory(category)
                    .WhereElementIsNotElementType();

                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level != null)
                    {
                        collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                    }
                }

                var elements = collector.ToList();

                // Compare each pair of elements
                for (int i = 0; i < elements.Count; i++)
                {
                    for (int j = i + 1; j < elements.Count; j++)
                    {
                        var elem1 = elements[i];
                        var elem2 = elements[j];

                        var overlapResult = CheckElementOverlap(elem1, elem2, toleranceFeet);
                        if (overlapResult.HasValue)
                        {
                            overlaps.Add((elem1, elem2, overlapResult.Value.overlapType, overlapResult.Value.distance));
                        }
                    }
                }
            }
            catch
            {
                // Skip this category if error
            }

            return overlaps;
        }

        private (string overlapType, double distance)? CheckElementOverlap(Element elem1, Element elem2, double toleranceFeet)
        {
            try
            {
                // Get locations
                var loc1 = elem1.Location;
                var loc2 = elem2.Location;

                if (loc1 == null || loc2 == null)
                    return null;

                // Point-based elements (columns)
                if (loc1 is LocationPoint lp1 && loc2 is LocationPoint lp2)
                {
                    double distance = lp1.Point.DistanceTo(lp2.Point);
                    if (distance <= toleranceFeet)
                    {
                        if (distance < 0.001) // Nearly exact same point
                            return ("DUPLICATE - Same location", distance);
                        else
                            return ("OVERLAP - Very close", distance);
                    }
                }
                // Curve-based elements (walls, beams)
                else if (loc1 is LocationCurve lc1 && loc2 is LocationCurve lc2)
                {
                    var curve1 = lc1.Curve;
                    var curve2 = lc2.Curve;

                    // Check if curves are nearly identical (same start and end points)
                    var start1 = curve1.GetEndPoint(0);
                    var end1 = curve1.GetEndPoint(1);
                    var start2 = curve2.GetEndPoint(0);
                    var end2 = curve2.GetEndPoint(1);

                    // Check if same direction
                    double distStartStart = start1.DistanceTo(start2);
                    double distEndEnd = end1.DistanceTo(end2);
                    double distStartEnd = start1.DistanceTo(end2);
                    double distEndStart = end1.DistanceTo(start2);

                    // Same direction overlap
                    if (distStartStart <= toleranceFeet && distEndEnd <= toleranceFeet)
                    {
                        double avgDist = (distStartStart + distEndEnd) / 2;
                        if (avgDist < 0.001)
                            return ("DUPLICATE - Identical curve", avgDist);
                        else
                            return ("OVERLAP - Nearly identical", avgDist);
                    }
                    // Opposite direction overlap
                    else if (distStartEnd <= toleranceFeet && distEndStart <= toleranceFeet)
                    {
                        double avgDist = (distStartEnd + distEndStart) / 2;
                        if (avgDist < 0.001)
                            return ("DUPLICATE - Identical curve (reversed)", avgDist);
                        else
                            return ("OVERLAP - Nearly identical (reversed)", avgDist);
                    }

                    // Check for partial overlap (one curve inside another)
                    var midPoint1 = (start1 + end1) / 2;
                    var midPoint2 = (start2 + end2) / 2;
                    double midDistance = midPoint1.DistanceTo(midPoint2);

                    if (midDistance <= toleranceFeet)
                    {
                        // Check if curves are parallel and overlapping
                        double length1 = curve1.Length;
                        double length2 = curve2.Length;

                        if (Math.Abs(length1 - length2) < toleranceFeet * 10)
                        {
                            return ("OVERLAP - Parallel curves at same location", midDistance);
                        }
                    }
                }
                // Bounding box intersection for other elements
                else
                {
                    var bb1 = elem1.get_BoundingBox(null);
                    var bb2 = elem2.get_BoundingBox(null);

                    if (bb1 != null && bb2 != null)
                    {
                        var center1 = (bb1.Min + bb1.Max) / 2;
                        var center2 = (bb2.Min + bb2.Max) / 2;
                        double distance = center1.DistanceTo(center2);

                        // Check if bounding boxes overlap significantly
                        if (BoundingBoxesOverlap(bb1, bb2, toleranceFeet))
                        {
                            if (distance < toleranceFeet)
                                return ("OVERLAP - Same bounding box center", distance);
                        }
                    }
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        private bool BoundingBoxesOverlap(BoundingBoxXYZ bb1, BoundingBoxXYZ bb2, double tolerance)
        {
            // Check if bounding boxes intersect (with tolerance)
            return bb1.Min.X - tolerance <= bb2.Max.X &&
                   bb1.Max.X + tolerance >= bb2.Min.X &&
                   bb1.Min.Y - tolerance <= bb2.Max.Y &&
                   bb1.Max.Y + tolerance >= bb2.Min.Y &&
                   bb1.Min.Z - tolerance <= bb2.Max.Z &&
                   bb1.Max.Z + tolerance >= bb2.Min.Z;
        }

        /// <summary>
        /// Finds elements by their cross-section dimensions (height, width, thickness)
        /// Supports: Beams, Columns, Walls, Floors
        /// </summary>
        public string FindElementsByDimensions(string categoryName, double? minHeightCm = null, double? maxHeightCm = null,
            double? minWidthCm = null, double? maxWidthCm = null, string levelName = null, bool listElements = true)
        {
            try
            {
                var result = new StringBuilder();
                string levelInfo = !string.IsNullOrEmpty(levelName) ? $" on level '{levelName}'" : "";

                // Convert cm to feet (Revit internal units)
                double? minHeightFeet = minHeightCm.HasValue ? minHeightCm.Value / 30.48 : null;
                double? maxHeightFeet = maxHeightCm.HasValue ? maxHeightCm.Value / 30.48 : null;
                double? minWidthFeet = minWidthCm.HasValue ? minWidthCm.Value / 30.48 : null;
                double? maxWidthFeet = maxWidthCm.HasValue ? maxWidthCm.Value / 30.48 : null;

                BuiltInCategory builtInCategory;
                string displayCategoryName;

                switch (categoryName.ToLower())
                {
                    case "beams":
                    case "קורות":
                        builtInCategory = BuiltInCategory.OST_StructuralFraming;
                        displayCategoryName = "Beams (קורות)";
                        break;
                    case "columns":
                    case "עמודים":
                        builtInCategory = BuiltInCategory.OST_StructuralColumns;
                        displayCategoryName = "Columns (עמודים)";
                        break;
                    case "walls":
                    case "קירות":
                        builtInCategory = BuiltInCategory.OST_Walls;
                        displayCategoryName = "Walls (קירות)";
                        break;
                    case "floors":
                    case "רצפות":
                        builtInCategory = BuiltInCategory.OST_Floors;
                        displayCategoryName = "Floors (רצפות)";
                        break;
                    default:
                        return $"Error: Unsupported category '{categoryName}'. Use: Beams, Columns, Walls, or Floors";
                }

                // Build filter description
                var filterParts = new List<string>();
                if (minHeightCm.HasValue) filterParts.Add($"height ≥ {minHeightCm}cm");
                if (maxHeightCm.HasValue) filterParts.Add($"height ≤ {maxHeightCm}cm");
                if (minWidthCm.HasValue) filterParts.Add($"width ≥ {minWidthCm}cm");
                if (maxWidthCm.HasValue) filterParts.Add($"width ≤ {maxWidthCm}cm");
                string filterDesc = filterParts.Count > 0 ? string.Join(", ", filterParts) : "all sizes";

                result.AppendLine($"=== DIMENSION SEARCH: {displayCategoryName}{levelInfo} ===");
                result.AppendLine($"Filter: {filterDesc}");
                result.AppendLine();

                // Collect elements
                FilteredElementCollector collector = new FilteredElementCollector(_document)
                    .OfCategory(builtInCategory)
                    .WhereElementIsNotElementType();

                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level != null)
                    {
                        collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                    }
                }

                var matchingElements = new List<(Element elem, double height, double width, string typeName)>();

                foreach (var elem in collector)
                {
                    var dimensions = GetElementDimensions(elem, builtInCategory);
                    if (dimensions == null) continue;

                    double heightCm = dimensions.Value.height * 30.48;
                    double widthCm = dimensions.Value.width * 30.48;

                    // Apply filters
                    bool matches = true;
                    if (minHeightFeet.HasValue && dimensions.Value.height < minHeightFeet.Value) matches = false;
                    if (maxHeightFeet.HasValue && dimensions.Value.height > maxHeightFeet.Value) matches = false;
                    if (minWidthFeet.HasValue && dimensions.Value.width < minWidthFeet.Value) matches = false;
                    if (maxWidthFeet.HasValue && dimensions.Value.width > maxWidthFeet.Value) matches = false;

                    if (matches)
                    {
                        matchingElements.Add((elem, heightCm, widthCm, GetElementTypeName(elem)));
                    }
                }

                if (matchingElements.Count == 0)
                {
                    result.AppendLine($"❌ No {displayCategoryName} found matching the specified dimensions.");
                    return result.ToString();
                }

                result.AppendLine($"✅ Found {matchingElements.Count} element(s) matching criteria:");
                result.AppendLine();

                // Group by type
                var groupedByType = matchingElements.GroupBy(e => e.typeName);

                foreach (var typeGroup in groupedByType.OrderByDescending(g => g.Count()))
                {
                    var first = typeGroup.First();
                    result.AppendLine($"▶ {typeGroup.Key}");
                    result.AppendLine($"  Count: {typeGroup.Count()}");
                    result.AppendLine($"  Dimensions: {first.height:F1}cm × {first.width:F1}cm");

                    if (listElements && typeGroup.Count() <= 20)
                    {
                        result.AppendLine($"  Element IDs: {string.Join(", ", typeGroup.Select(e => e.elem.Id.Value))}");
                    }
                    result.AppendLine();
                }

                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total matching elements: {matchingElements.Count}");
                result.AppendLine($"Unique types: {groupedByType.Count()}");

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error finding elements by dimensions: {ex.Message}";
            }
        }

        /// <summary>
        /// Gets the height and width dimensions of an element based on its category
        /// </summary>
        private (double height, double width)? GetElementDimensions(Element element, BuiltInCategory category)
        {
            try
            {
                switch (category)
                {
                    case BuiltInCategory.OST_StructuralFraming: // Beams
                    case BuiltInCategory.OST_StructuralColumns: // Columns
                        if (element is FamilyInstance fi && fi.Symbol != null)
                        {
                            // Try to get dimensions from type parameters
                            var symbol = fi.Symbol;
                            double height = 0, width = 0;

                            // === METHOD 1: Symbol parameters ===
                            // Height parameters (many possible names in different languages/families)
                            string[] heightNames = { "h", "H", "Height", "d", "D", "Depth", "Section Height",
                                                     "Structural Depth", "bf", "גובה", "עומק", "Ht", "Section Depth" };
                            foreach (var name in heightNames)
                            {
                                var param = symbol.LookupParameter(name);
                                if (param != null && param.HasValue && param.StorageType == StorageType.Double)
                                {
                                    height = param.AsDouble();
                                    if (height > 0) break;
                                }
                            }

                            // Width parameters
                            string[] widthNames = { "b", "B", "Width", "w", "W", "Section Width",
                                                    "Structural Width", "tf", "רוחב", "Wd", "Section Breadth" };
                            foreach (var name in widthNames)
                            {
                                var param = symbol.LookupParameter(name);
                                if (param != null && param.HasValue && param.StorageType == StorageType.Double)
                                {
                                    width = param.AsDouble();
                                    if (width > 0) break;
                                }
                            }

                            // === METHOD 2: Instance parameters ===
                            if (height == 0)
                            {
                                foreach (var name in heightNames)
                                {
                                    var param = element.LookupParameter(name);
                                    if (param != null && param.HasValue && param.StorageType == StorageType.Double)
                                    {
                                        height = param.AsDouble();
                                        if (height > 0) break;
                                    }
                                }
                            }

                            if (width == 0)
                            {
                                foreach (var name in widthNames)
                                {
                                    var param = element.LookupParameter(name);
                                    if (param != null && param.HasValue && param.StorageType == StorageType.Double)
                                    {
                                        width = param.AsDouble();
                                        if (width > 0) break;
                                    }
                                }
                            }

                            // === METHOD 3: Built-in dimension parameters ===
                            if (height == 0 || width == 0)
                            {
                                // Try structural framing specific parameters
                                if (category == BuiltInCategory.OST_StructuralFraming)
                                {
                                    if (height == 0)
                                    {
                                        var heightParam = element.get_Parameter(BuiltInParameter.STRUCTURAL_FRAME_CUT_LENGTH);
                                        if (heightParam == null || !heightParam.HasValue)
                                            heightParam = element.get_Parameter(BuiltInParameter.INSTANCE_LENGTH_PARAM);
                                        // Note: These might be length, not section height
                                    }
                                }
                            }

                            // === METHOD 4: Geometry analysis ===
                            if (height == 0 || width == 0)
                            {
                                try
                                {
                                    var geomOptions = new Options();
                                    geomOptions.ComputeReferences = false;
                                    geomOptions.DetailLevel = ViewDetailLevel.Coarse;
                                    var geom = element.get_Geometry(geomOptions);

                                    if (geom != null)
                                    {
                                        foreach (var geomObj in geom)
                                        {
                                            Solid solid = null;
                                            if (geomObj is Solid s && s.Volume > 0)
                                                solid = s;
                                            else if (geomObj is GeometryInstance gi)
                                            {
                                                foreach (var instGeom in gi.GetInstanceGeometry())
                                                {
                                                    if (instGeom is Solid instSolid && instSolid.Volume > 0)
                                                    {
                                                        solid = instSolid;
                                                        break;
                                                    }
                                                }
                                            }

                                            if (solid != null)
                                            {
                                                // Get cross-section from solid faces
                                                var bb = solid.GetBoundingBox();
                                                if (bb != null)
                                                {
                                                    var size = bb.Max - bb.Min;
                                                    if (category == BuiltInCategory.OST_StructuralFraming)
                                                    {
                                                        // Beam section: height = Z, width = smaller of X/Y
                                                        if (height == 0) height = size.Z;
                                                        if (width == 0) width = Math.Min(size.X, size.Y);
                                                    }
                                                    else // Columns
                                                    {
                                                        // Column section: dimensions in X-Y plane
                                                        if (height == 0) height = Math.Max(size.X, size.Y);
                                                        if (width == 0) width = Math.Min(size.X, size.Y);
                                                    }
                                                }
                                                if (height > 0 && width > 0) break;
                                            }
                                        }
                                    }
                                }
                                catch { }
                            }

                            // === METHOD 5: Bounding box fallback ===
                            if (height == 0 || width == 0)
                            {
                                var bb = element.get_BoundingBox(null);
                                if (bb != null)
                                {
                                    var size = bb.Max - bb.Min;

                                    // For beams (horizontal), section is typically in Z and smallest horizontal
                                    if (category == BuiltInCategory.OST_StructuralFraming)
                                    {
                                        // Section height is Z dimension
                                        if (height == 0) height = size.Z;
                                        // Section width is smaller of X or Y (the one that's not the beam length)
                                        if (width == 0) width = Math.Min(size.X, size.Y);
                                    }
                                    else // Columns (vertical)
                                    {
                                        // For columns, X and Y are section dimensions
                                        if (height == 0) height = Math.Max(size.X, size.Y);
                                        if (width == 0) width = Math.Min(size.X, size.Y);
                                    }
                                }
                            }

                            if (height > 0 && width > 0)
                                return (height, width);
                        }
                        break;

                    case BuiltInCategory.OST_Walls: // Walls
                        if (element is Wall wall)
                        {
                            double thickness = 0;
                            double height = 0;
                            var wallType = wall.WallType;

                            // === GET WALL THICKNESS ===
                            // Method 1: Built-in parameter WALL_ATTR_WIDTH_PARAM
                            var widthParam = wallType?.get_Parameter(BuiltInParameter.WALL_ATTR_WIDTH_PARAM);
                            if (widthParam != null && widthParam.HasValue)
                                thickness = widthParam.AsDouble();

                            // Method 2: Try compound structure width
                            if (thickness == 0 && wallType != null)
                            {
                                try
                                {
                                    var compoundStructure = wallType.GetCompoundStructure();
                                    if (compoundStructure != null)
                                    {
                                        thickness = compoundStructure.GetWidth();
                                    }
                                }
                                catch { }
                            }

                            // Method 3: Try looking up by common parameter names
                            if (thickness == 0)
                            {
                                string[] thicknessNames = { "Width", "Thickness", "Wall Thickness", "עובי", "רוחב" };
                                foreach (var name in thicknessNames)
                                {
                                    var param = wallType?.LookupParameter(name) ?? wall.LookupParameter(name);
                                    if (param != null && param.HasValue && param.StorageType == StorageType.Double)
                                    {
                                        thickness = param.AsDouble();
                                        if (thickness > 0) break;
                                    }
                                }
                            }

                            // Method 4: Calculate from bounding box (horizontal extent)
                            if (thickness == 0)
                            {
                                var bb = wall.get_BoundingBox(null);
                                if (bb != null)
                                {
                                    // Wall thickness is the smaller of X or Y extent (the one perpendicular to wall direction)
                                    double xSize = bb.Max.X - bb.Min.X;
                                    double ySize = bb.Max.Y - bb.Min.Y;
                                    // Use the smaller dimension as thickness (assuming the larger is wall length)
                                    thickness = Math.Min(xSize, ySize);
                                }
                            }

                            // === GET WALL HEIGHT ===
                            // Method 1: Built-in parameter WALL_USER_HEIGHT_PARAM
                            var heightParam = wall.get_Parameter(BuiltInParameter.WALL_USER_HEIGHT_PARAM);
                            if (heightParam != null && heightParam.HasValue)
                                height = heightParam.AsDouble();

                            // Method 2: Try other height parameters
                            if (height == 0)
                            {
                                string[] heightNames = { "Unconnected Height", "Height", "גובה" };
                                foreach (var name in heightNames)
                                {
                                    var param = wall.LookupParameter(name);
                                    if (param != null && param.HasValue && param.StorageType == StorageType.Double)
                                    {
                                        height = param.AsDouble();
                                        if (height > 0) break;
                                    }
                                }
                            }

                            // Method 3: Calculate from bounding box Z height
                            if (height == 0)
                            {
                                var bb = wall.get_BoundingBox(null);
                                if (bb != null)
                                {
                                    height = bb.Max.Z - bb.Min.Z;
                                }
                            }

                            if (thickness > 0)
                                return (height, thickness); // height = wall height, width = wall thickness
                        }
                        break;

                    case BuiltInCategory.OST_Floors: // Floors
                        if (element is Floor floor)
                        {
                            double thickness = 0;

                            // Method 1: Try from FloorType
                            var floorType = _document.GetElement(floor.GetTypeId()) as FloorType;
                            if (floorType != null)
                            {
                                // Try multiple parameter approaches
                                var thicknessParam = floorType.get_Parameter(BuiltInParameter.FLOOR_ATTR_THICKNESS_PARAM);
                                if (thicknessParam != null && thicknessParam.HasValue)
                                    thickness = thicknessParam.AsDouble();

                                // Try looking up by name
                                if (thickness == 0)
                                {
                                    var defaultThickness = floorType.LookupParameter("Default Thickness") ??
                                                           floorType.LookupParameter("Thickness") ??
                                                           floorType.LookupParameter("עובי");
                                    if (defaultThickness != null && defaultThickness.HasValue)
                                        thickness = defaultThickness.AsDouble();
                                }

                                // Method 2: Try to get from compound structure
                                if (thickness == 0)
                                {
                                    try
                                    {
                                        var compoundStructure = floorType.GetCompoundStructure();
                                        if (compoundStructure != null)
                                        {
                                            thickness = compoundStructure.GetWidth();
                                        }
                                    }
                                    catch { }
                                }
                            }

                            // Method 3: Calculate from bounding box Z height
                            if (thickness == 0)
                            {
                                var bb = element.get_BoundingBox(null);
                                if (bb != null)
                                {
                                    thickness = bb.Max.Z - bb.Min.Z;
                                }
                            }

                            if (thickness > 0)
                                return (thickness, thickness); // For floors, height = width = thickness
                        }
                        break;
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Gets the type name of an element
        /// </summary>
        private string GetElementTypeName(Element element)
        {
            try
            {
                var typeId = element.GetTypeId();
                if (typeId != null && typeId != ElementId.InvalidElementId)
                {
                    var typeElem = _document.GetElement(typeId);
                    if (typeElem != null)
                        return typeElem.Name;
                }

                // For family instances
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

        /// <summary>
        /// Measures distance between elements (center to center, horizontal/axial distance)
        /// Can measure between specific IDs or analyze all elements in a category
        /// </summary>
        public string MeasureDistanceBetweenElements(string elementId1 = null, string elementId2 = null,
            string categoryName = null, string levelName = null, string analysisType = "statistics", int maxResults = 10)
        {
            try
            {
                var result = new StringBuilder();

                // Case 1: Two specific element IDs provided
                if (!string.IsNullOrEmpty(elementId1) && !string.IsNullOrEmpty(elementId2))
                {
                    return MeasureDistanceBetweenTwoElements(elementId1, elementId2);
                }

                // Case 2: Category analysis
                if (string.IsNullOrEmpty(categoryName))
                {
                    return "Error: Either provide two element IDs or a category name to analyze distances.";
                }

                // Determine category
                BuiltInCategory builtInCategory;
                string displayCategoryName;

                switch (categoryName.ToLower())
                {
                    case "columns":
                    case "structural columns":
                    case "עמודים":
                        builtInCategory = BuiltInCategory.OST_StructuralColumns;
                        displayCategoryName = "Columns (עמודים)";
                        break;
                    case "walls":
                    case "קירות":
                        builtInCategory = BuiltInCategory.OST_Walls;
                        displayCategoryName = "Walls (קירות)";
                        break;
                    case "beams":
                    case "structural framing":
                    case "קורות":
                        builtInCategory = BuiltInCategory.OST_StructuralFraming;
                        displayCategoryName = "Beams (קורות)";
                        break;
                    default:
                        return $"Error: Unsupported category '{categoryName}'. Use: Columns, Walls, or Beams";
                }

                string levelInfo = !string.IsNullOrEmpty(levelName) ? $" on level '{levelName}'" : "";
                result.AppendLine($"=== DISTANCE ANALYSIS: {displayCategoryName}{levelInfo} ===");
                result.AppendLine();

                // Collect elements
                FilteredElementCollector collector = new FilteredElementCollector(_document)
                    .OfCategory(builtInCategory)
                    .WhereElementIsNotElementType();

                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level != null)
                    {
                        collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                    }
                }

                var elements = collector.ToList();

                if (elements.Count < 2)
                {
                    return $"Need at least 2 elements to measure distance. Found {elements.Count} {displayCategoryName}.";
                }

                result.AppendLine($"Analyzing {elements.Count} elements...");
                result.AppendLine();

                // Get center points for all elements
                var elementCenters = new List<(Element elem, XYZ center)>();
                foreach (var elem in elements)
                {
                    var center = GetElementCenterPoint(elem);
                    if (center != null)
                    {
                        elementCenters.Add((elem, center));
                    }
                }

                if (elementCenters.Count < 2)
                {
                    return "Error: Could not determine center points for enough elements.";
                }

                // Calculate all pairwise distances
                var distances = new List<(Element elem1, Element elem2, double distanceHorizontal, double distance3D)>();

                for (int i = 0; i < elementCenters.Count; i++)
                {
                    for (int j = i + 1; j < elementCenters.Count; j++)
                    {
                        var p1 = elementCenters[i].center;
                        var p2 = elementCenters[j].center;

                        // Horizontal distance (XY plane only - axial distance)
                        double horizontalDist = Math.Sqrt(Math.Pow(p2.X - p1.X, 2) + Math.Pow(p2.Y - p1.Y, 2));

                        // 3D distance
                        double dist3D = p1.DistanceTo(p2);

                        distances.Add((elementCenters[i].elem, elementCenters[j].elem, horizontalDist, dist3D));
                    }
                }

                // Sort and analyze based on analysis type
                switch (analysisType?.ToLower())
                {
                    case "nearest":
                        distances = distances.OrderBy(d => d.distanceHorizontal).ToList();
                        result.AppendLine($"▶ NEAREST PAIRS (smallest horizontal distance):");
                        result.AppendLine();
                        foreach (var d in distances.Take(maxResults))
                        {
                            double distM = d.distanceHorizontal * 0.3048;
                            result.AppendLine($"  • {GetElementTypeName(d.elem1)} (ID: {d.elem1.Id.Value})");
                            result.AppendLine($"    ↔ {GetElementTypeName(d.elem2)} (ID: {d.elem2.Id.Value})");
                            result.AppendLine($"    Horizontal Distance: {distM:F3} m ({d.distanceHorizontal:F2} ft)");
                            result.AppendLine();
                        }
                        break;

                    case "farthest":
                        distances = distances.OrderByDescending(d => d.distanceHorizontal).ToList();
                        result.AppendLine($"▶ FARTHEST PAIRS (largest horizontal distance):");
                        result.AppendLine();
                        foreach (var d in distances.Take(maxResults))
                        {
                            double distM = d.distanceHorizontal * 0.3048;
                            result.AppendLine($"  • {GetElementTypeName(d.elem1)} (ID: {d.elem1.Id.Value})");
                            result.AppendLine($"    ↔ {GetElementTypeName(d.elem2)} (ID: {d.elem2.Id.Value})");
                            result.AppendLine($"    Horizontal Distance: {distM:F3} m ({d.distanceHorizontal:F2} ft)");
                            result.AppendLine();
                        }
                        break;

                    case "all":
                        distances = distances.OrderBy(d => d.distanceHorizontal).ToList();
                        result.AppendLine($"▶ ALL DISTANCES (sorted by horizontal distance):");
                        result.AppendLine();
                        foreach (var d in distances.Take(maxResults))
                        {
                            double distM = d.distanceHorizontal * 0.3048;
                            result.AppendLine($"  ID {d.elem1.Id.Value} ↔ ID {d.elem2.Id.Value}: {distM:F3} m");
                        }
                        if (distances.Count > maxResults)
                        {
                            result.AppendLine($"  ... and {distances.Count - maxResults} more pairs");
                        }
                        result.AppendLine();
                        break;

                    case "statistics":
                    default:
                        // Calculate statistics
                        double minDist = distances.Min(d => d.distanceHorizontal) * 0.3048;
                        double maxDist = distances.Max(d => d.distanceHorizontal) * 0.3048;
                        double avgDist = distances.Average(d => d.distanceHorizontal) * 0.3048;

                        var nearestPair = distances.OrderBy(d => d.distanceHorizontal).First();
                        var farthestPair = distances.OrderByDescending(d => d.distanceHorizontal).First();

                        result.AppendLine($"▶ DISTANCE STATISTICS:");
                        result.AppendLine();
                        result.AppendLine($"  Total pairs analyzed: {distances.Count}");
                        result.AppendLine();
                        result.AppendLine($"  📏 Minimum Distance: {minDist:F3} m ({minDist * 100:F1} cm)");
                        result.AppendLine($"     Between: ID {nearestPair.elem1.Id.Value} ↔ ID {nearestPair.elem2.Id.Value}");
                        result.AppendLine();
                        result.AppendLine($"  📏 Maximum Distance: {maxDist:F3} m ({maxDist * 100:F1} cm)");
                        result.AppendLine($"     Between: ID {farthestPair.elem1.Id.Value} ↔ ID {farthestPair.elem2.Id.Value}");
                        result.AppendLine();
                        result.AppendLine($"  📊 Average Distance: {avgDist:F3} m ({avgDist * 100:F1} cm)");
                        result.AppendLine();

                        // Show a few examples
                        result.AppendLine($"▶ SAMPLE DISTANCES:");
                        result.AppendLine();
                        foreach (var d in distances.OrderBy(d => d.distanceHorizontal).Take(5))
                        {
                            double distM = d.distanceHorizontal * 0.3048;
                            result.AppendLine($"  ID {d.elem1.Id.Value} ↔ ID {d.elem2.Id.Value}: {distM:F3} m");
                        }
                        break;
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error measuring distances: {ex.Message}";
            }
        }

        /// <summary>
        /// Measures distance between two specific elements by ID
        /// </summary>
        private string MeasureDistanceBetweenTwoElements(string elementId1, string elementId2)
        {
            try
            {
                if (!long.TryParse(elementId1, out long id1) || !long.TryParse(elementId2, out long id2))
                {
                    return "Error: Invalid element ID format. Please provide numeric IDs.";
                }

                var elem1 = _document.GetElement(new ElementId(id1));
                var elem2 = _document.GetElement(new ElementId(id2));

                if (elem1 == null)
                    return $"Error: Element with ID {elementId1} not found.";
                if (elem2 == null)
                    return $"Error: Element with ID {elementId2} not found.";

                var center1 = GetElementCenterPoint(elem1);
                var center2 = GetElementCenterPoint(elem2);

                if (center1 == null || center2 == null)
                {
                    return "Error: Could not determine center points for one or both elements.";
                }

                // Calculate distances
                double horizontalDist = Math.Sqrt(Math.Pow(center2.X - center1.X, 2) + Math.Pow(center2.Y - center1.Y, 2));
                double verticalDist = Math.Abs(center2.Z - center1.Z);
                double dist3D = center1.DistanceTo(center2);

                // Convert to meters
                double horizontalM = horizontalDist * 0.3048;
                double verticalM = verticalDist * 0.3048;
                double dist3DM = dist3D * 0.3048;

                var result = new StringBuilder();
                result.AppendLine($"=== DISTANCE MEASUREMENT ===");
                result.AppendLine();
                result.AppendLine($"Element 1: {GetElementTypeName(elem1)}");
                result.AppendLine($"  ID: {elem1.Id.Value}");
                result.AppendLine($"  Category: {elem1.Category?.Name ?? "N/A"}");
                result.AppendLine($"  Center: ({center1.X * 0.3048:F3}m, {center1.Y * 0.3048:F3}m, {center1.Z * 0.3048:F3}m)");
                result.AppendLine();
                result.AppendLine($"Element 2: {GetElementTypeName(elem2)}");
                result.AppendLine($"  ID: {elem2.Id.Value}");
                result.AppendLine($"  Category: {elem2.Category?.Name ?? "N/A"}");
                result.AppendLine($"  Center: ({center2.X * 0.3048:F3}m, {center2.Y * 0.3048:F3}m, {center2.Z * 0.3048:F3}m)");
                result.AppendLine();
                result.AppendLine($"=== DISTANCES ===");
                result.AppendLine();
                result.AppendLine($"📏 Horizontal Distance (XY): {horizontalM:F3} m ({horizontalM * 100:F1} cm)");
                result.AppendLine($"📏 Vertical Distance (Z): {verticalM:F3} m ({verticalM * 100:F1} cm)");
                result.AppendLine($"📏 3D Distance: {dist3DM:F3} m ({dist3DM * 100:F1} cm)");

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error measuring distance: {ex.Message}";
            }
        }

        /// <summary>
        /// Gets the center point of an element (for distance calculations)
        /// </summary>
        private XYZ GetElementCenterPoint(Element element)
        {
            try
            {
                // Method 1: LocationPoint (for columns, point-based elements)
                if (element.Location is LocationPoint lp)
                {
                    return lp.Point;
                }

                // Method 2: LocationCurve midpoint (for walls, beams)
                if (element.Location is LocationCurve lc)
                {
                    var curve = lc.Curve;
                    return (curve.GetEndPoint(0) + curve.GetEndPoint(1)) / 2;
                }

                // Method 3: Bounding box center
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

        /// <summary>
        /// Finds elements that span across multiple levels
        /// </summary>
        public string FindMultiLevelElements(string categoryName, int minLevelsSpanned = 2, bool includeDetails = true, int maxResults = 50)
        {
            try
            {
                var result = new StringBuilder();

                // Get all levels sorted by elevation
                var levels = new FilteredElementCollector(_document)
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
                    var elements = new FilteredElementCollector(_document)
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
                    result.AppendLine($"✅ No elements found spanning {minLevelsSpanned}+ levels.");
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

                result.AppendLine($"⚠️ Found {multiLevelElements.Count} element(s) spanning multiple levels:");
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
                        result.AppendLine($"  📊 Spanning {spanGroup.Key} levels ({spanGroup.Count()} elements):");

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
        /// Gets the level span information for an element
        /// </summary>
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
                    // Get base constraint
                    var baseConstraintParam = wall.get_Parameter(BuiltInParameter.WALL_BASE_CONSTRAINT);
                    if (baseConstraintParam != null && baseConstraintParam.HasValue)
                    {
                        var baseLevelId = baseConstraintParam.AsElementId();
                        var baseLevel = _document.GetElement(baseLevelId) as Level;
                        if (baseLevel != null)
                        {
                            baseLevelName = baseLevel.Name;
                            baseElevation = baseLevel.Elevation;

                            // Add base offset
                            var baseOffsetParam = wall.get_Parameter(BuiltInParameter.WALL_BASE_OFFSET);
                            if (baseOffsetParam != null && baseOffsetParam.HasValue)
                            {
                                baseElevation += baseOffsetParam.AsDouble();
                            }
                        }
                    }

                    // Get top constraint
                    var topConstraintParam = wall.get_Parameter(BuiltInParameter.WALL_HEIGHT_TYPE);
                    if (topConstraintParam != null && topConstraintParam.HasValue)
                    {
                        var topLevelId = topConstraintParam.AsElementId();
                        var topLevel = _document.GetElement(topLevelId) as Level;
                        if (topLevel != null)
                        {
                            topLevelName = topLevel.Name;
                            topElevation = topLevel.Elevation;

                            // Add top offset
                            var topOffsetParam = wall.get_Parameter(BuiltInParameter.WALL_TOP_OFFSET);
                            if (topOffsetParam != null && topOffsetParam.HasValue)
                            {
                                topElevation += topOffsetParam.AsDouble();
                            }
                        }
                        else
                        {
                            // Unconnected height - calculate from wall height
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
                    // Get base level
                    var baseLevelParam = fi.get_Parameter(BuiltInParameter.FAMILY_BASE_LEVEL_PARAM);
                    if (baseLevelParam != null && baseLevelParam.HasValue)
                    {
                        var baseLevelId = baseLevelParam.AsElementId();
                        var baseLevel = _document.GetElement(baseLevelId) as Level;
                        if (baseLevel != null)
                        {
                            baseLevelName = baseLevel.Name;
                            baseElevation = baseLevel.Elevation;

                            // Add base offset
                            var baseOffsetParam = fi.get_Parameter(BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM);
                            if (baseOffsetParam != null && baseOffsetParam.HasValue)
                            {
                                baseElevation += baseOffsetParam.AsDouble();
                            }
                        }
                    }

                    // Get top level
                    var topLevelParam = fi.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_PARAM);
                    if (topLevelParam != null && topLevelParam.HasValue)
                    {
                        var topLevelId = topLevelParam.AsElementId();
                        var topLevel = _document.GetElement(topLevelId) as Level;
                        if (topLevel != null)
                        {
                            topLevelName = topLevel.Name;
                            topElevation = topLevel.Elevation;

                            // Add top offset
                            var topOffsetParam = fi.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM);
                            if (topOffsetParam != null && topOffsetParam.HasValue)
                            {
                                topElevation += topOffsetParam.AsDouble();
                            }
                        }
                    }

                    // If no top level, try to get from bounding box or length parameter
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
                    // For other elements, use bounding box
                    var bb = element.get_BoundingBox(null);
                    if (bb != null)
                    {
                        baseElevation = bb.Min.Z;
                        topElevation = bb.Max.Z;
                        baseLevelName = FindNearestLevel(baseElevation, levels)?.Name ?? "Unknown";
                        topLevelName = FindNearestLevel(topElevation, levels)?.Name ?? "Unknown";
                    }
                }

                // Calculate how many levels this element spans
                if (topElevation <= baseElevation)
                {
                    return null; // Invalid or zero-height element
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

        /// <summary>
        /// Finds the nearest level to a given elevation
        /// </summary>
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

        /// <summary>
        /// Counts how many levels are within a given elevation range
        /// </summary>
        private int CountLevelsInRange(double baseElevation, double topElevation, List<Level> levels)
        {
            int count = 0;
            const double tolerance = 0.01; // Small tolerance in feet

            foreach (var level in levels)
            {
                // Level is within range if its elevation is between base and top
                if (level.Elevation >= baseElevation - tolerance && level.Elevation <= topElevation + tolerance)
                {
                    count++;
                }
            }

            // If element spans from below one level to above another, count at least 2
            if (count == 0)
            {
                // Find levels that the element passes through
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
                    result.AppendLine("✅ No disconnected elements found!");
                }
                else
                {
                    result.AppendLine($"⚠️ Total issues found: {totalIssues}");
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error finding disconnected elements: {ex.Message}";
            }
        }

        /// <summary>
        /// Check for columns not positioned on floors
        /// </summary>
        private int CheckColumnsNotOnFloors(StringBuilder result, Level filterLevel, double toleranceFt, bool includeDetails, int maxResults)
        {
            result.AppendLine("▶ COLUMNS NOT ON FLOORS:");
            result.AppendLine();

            // Get all floors
            var floors = new FilteredElementCollector(_document)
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

            // Get all columns
            var columnsCollector = new FilteredElementCollector(_document)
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

                // Check if column base is on any floor
                bool isOnFloor = false;
                foreach (var floor in floors)
                {
                    var floorBB = floor.get_BoundingBox(null);
                    if (floorBB == null) continue;

                    // Check if column is within floor's XY bounds and near floor's Z elevation
                    if (columnPoint.X >= floorBB.Min.X - toleranceFt && columnPoint.X <= floorBB.Max.X + toleranceFt &&
                        columnPoint.Y >= floorBB.Min.Y - toleranceFt && columnPoint.Y <= floorBB.Max.Y + toleranceFt)
                    {
                        // Column is within floor XY bounds
                        var columnBB = column.get_BoundingBox(null);
                        if (columnBB != null)
                        {
                            double columnBase = columnBB.Min.Z;
                            // Check if column base is near floor top or bottom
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
                result.AppendLine("  ✅ All columns are properly positioned on floors.");
                result.AppendLine();
                return 0;
            }

            result.AppendLine($"  ⚠️ Found {floatingColumns.Count} floating column(s):");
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
                else
                {
                    result.Append($"{item.column.Id.Value}, ");
                }
            }

            if (floatingColumns.Count > maxResults)
            {
                result.AppendLine($"  ... and {floatingColumns.Count - maxResults} more");
            }
            result.AppendLine();

            return floatingColumns.Count;
        }

        /// <summary>
        /// Check for beams not connected to columns or walls at their ends
        /// </summary>
        private int CheckBeamsNoSupport(StringBuilder result, Level filterLevel, double toleranceFt, bool includeDetails, int maxResults)
        {
            result.AppendLine("▶ BEAMS WITHOUT PROPER SUPPORT:");
            result.AppendLine();

            // Get all columns and walls as potential supports
            var columns = new FilteredElementCollector(_document)
                .OfCategory(BuiltInCategory.OST_StructuralColumns)
                .WhereElementIsNotElementType()
                .ToList();

            var walls = new FilteredElementCollector(_document)
                .OfCategory(BuiltInCategory.OST_Walls)
                .WhereElementIsNotElementType()
                .Cast<Wall>()
                .Where(w => w.WallType.Kind == WallKind.Basic) // Only structural walls
                .Cast<Element>()
                .ToList();

            var supports = columns.Concat(walls).ToList();

            if (supports.Count == 0)
            {
                result.AppendLine("  No columns or walls in project to check against.");
                result.AppendLine();
                return 0;
            }

            // Get support points/bounds
            var supportBounds = new List<BoundingBoxXYZ>();
            foreach (var support in supports)
            {
                var bb = support.get_BoundingBox(null);
                if (bb != null) supportBounds.Add(bb);
            }

            // Get all beams
            var beamsCollector = new FilteredElementCollector(_document)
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
                result.AppendLine("  ✅ All beams are properly supported.");
                result.AppendLine();
                return 0;
            }

            result.AppendLine($"  ⚠️ Found {unsupportedBeams.Count} beam(s) without proper support:");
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
                else
                {
                    result.Append($"{item.beam.Id.Value} ({item.issue}), ");
                }
            }

            if (unsupportedBeams.Count > maxResults)
            {
                result.AppendLine($"  ... and {unsupportedBeams.Count - maxResults} more");
            }
            result.AppendLine();

            return unsupportedBeams.Count;
        }

        /// <summary>
        /// Check if a point is near any support (column/wall)
        /// </summary>
        private bool IsPointNearSupport(XYZ point, List<BoundingBoxXYZ> supportBounds, double tolerance)
        {
            foreach (var bb in supportBounds)
            {
                // Check if point is within expanded bounding box
                if (point.X >= bb.Min.X - tolerance && point.X <= bb.Max.X + tolerance &&
                    point.Y >= bb.Min.Y - tolerance && point.Y <= bb.Max.Y + tolerance &&
                    point.Z >= bb.Min.Z - tolerance && point.Z <= bb.Max.Z + tolerance)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Check for walls with unconnected ends (not joining other walls)
        /// </summary>
        private int CheckWallsNoConnection(StringBuilder result, Level filterLevel, double toleranceFt, bool includeDetails, int maxResults)
        {
            result.AppendLine("▶ WALLS WITH UNCONNECTED ENDS:");
            result.AppendLine();

            var wallsCollector = new FilteredElementCollector(_document)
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

            // Get all wall endpoints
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

                // Check if endpoints connect to other walls
                foreach (var (otherWall, otherStart, otherEnd) in wallEndpoints)
                {
                    if (wall.Id == otherWall.Id) continue;

                    // Check start connection
                    if (!startConnected)
                    {
                        if (start.DistanceTo(otherStart) < toleranceFt ||
                            start.DistanceTo(otherEnd) < toleranceFt ||
                            IsPointOnLine(start, otherStart, otherEnd, toleranceFt))
                        {
                            startConnected = true;
                        }
                    }

                    // Check end connection
                    if (!endConnected)
                    {
                        if (end.DistanceTo(otherStart) < toleranceFt ||
                            end.DistanceTo(otherEnd) < toleranceFt ||
                            IsPointOnLine(end, otherStart, otherEnd, toleranceFt))
                        {
                            endConnected = true;
                        }
                    }

                    if (startConnected && endConnected) break;
                }

                // Report disconnected ends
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
                result.AppendLine("  ✅ All walls are properly connected.");
                result.AppendLine();
                return 0;
            }

            // Filter to only show walls with both ends free (more serious issue)
            var bothEndsFree = disconnectedWalls.Where(w => w.issue == "Both ends free").ToList();
            var oneEndFree = disconnectedWalls.Where(w => w.issue != "Both ends free").ToList();

            result.AppendLine($"  ⚠️ Found {bothEndsFree.Count} wall(s) with both ends free:");
            result.AppendLine($"  ⚠️ Found {oneEndFree.Count} wall(s) with one end free:");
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

        /// <summary>
        /// Check if a point lies on a line segment
        /// </summary>
        private bool IsPointOnLine(XYZ point, XYZ lineStart, XYZ lineEnd, double tolerance)
        {
            // Check if point is on the infinite line
            XYZ lineDir = (lineEnd - lineStart).Normalize();
            XYZ toPoint = point - lineStart;
            double projection = toPoint.DotProduct(lineDir);

            // Check if projection is within line segment
            double lineLength = lineStart.DistanceTo(lineEnd);
            if (projection < -tolerance || projection > lineLength + tolerance)
                return false;

            // Check perpendicular distance
            XYZ projectedPoint = lineStart + projection * lineDir;
            return point.DistanceTo(projectedPoint) < tolerance;
        }

        /// <summary>
        /// Check for doors/windows not properly hosted in walls
        /// </summary>
        private int CheckDoorsWindowsNoHost(StringBuilder result, Level filterLevel, bool includeDetails, int maxResults)
        {
            result.AppendLine("▶ DOORS/WINDOWS WITHOUT PROPER HOST:");
            result.AppendLine();

            var orphanElements = new List<(Element elem, string category)>();

            // Check doors
            var doorsCollector = new FilteredElementCollector(_document)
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

            // Check windows
            var windowsCollector = new FilteredElementCollector(_document)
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
                result.AppendLine("  ✅ All doors and windows are properly hosted in walls.");
                result.AppendLine();
                return 0;
            }

            result.AppendLine($"  ⚠️ Found {orphanElements.Count} element(s) without proper host:");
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

        /// <summary>
        /// Check for floors not supported by walls or columns
        /// </summary>
        private int CheckFloorsNoSupport(StringBuilder result, Level filterLevel, double toleranceFt, bool includeDetails, int maxResults)
        {
            result.AppendLine("▶ FLOORS WITHOUT PROPER SUPPORT:");
            result.AppendLine();

            // Get all supports (walls and columns)
            var walls = new FilteredElementCollector(_document)
                .OfCategory(BuiltInCategory.OST_Walls)
                .WhereElementIsNotElementType()
                .ToList();

            var columns = new FilteredElementCollector(_document)
                .OfCategory(BuiltInCategory.OST_StructuralColumns)
                .WhereElementIsNotElementType()
                .ToList();

            if (walls.Count == 0 && columns.Count == 0)
            {
                result.AppendLine("  No walls or columns to check support against.");
                result.AppendLine();
                return 0;
            }

            // Get support locations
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

            // Get floors
            var floorsCollector = new FilteredElementCollector(_document)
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

                // Count supports that are beneath this floor
                foreach (var supportBB in supportLocations)
                {
                    // Check if support is beneath floor and overlaps in XY
                    if (supportBB.Max.Z >= floorZ - toleranceFt &&
                        supportBB.Min.Z <= floorZ + toleranceFt)
                    {
                        // Check XY overlap
                        if (supportBB.Max.X >= floorBB.Min.X - toleranceFt &&
                            supportBB.Min.X <= floorBB.Max.X + toleranceFt &&
                            supportBB.Max.Y >= floorBB.Min.Y - toleranceFt &&
                            supportBB.Min.Y <= floorBB.Max.Y + toleranceFt)
                        {
                            supportCount++;
                        }
                    }
                }

                // Floor should have at least 2 supports (walls/columns)
                if (supportCount < 2)
                {
                    unsupportedFloors.Add((floor, supportCount));
                }
            }

            if (unsupportedFloors.Count == 0)
            {
                result.AppendLine("  ✅ All floors have adequate support.");
                result.AppendLine();
                return 0;
            }

            result.AppendLine($"  ⚠️ Found {unsupportedFloors.Count} floor(s) with insufficient support:");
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

        /// <summary>
        /// Analyzes floor connectivity - finds floors without walls/columns connected
        /// </summary>
        public string AnalyzeFloorConnections(string analysisType, string floorId = null, string levelName = null,
            int minConnections = 3, double toleranceCm = 15, bool includeDetails = true, int maxResults = 50)
        {
            try
            {
                var result = new StringBuilder();
                double toleranceFt = toleranceCm / 30.48;

                result.AppendLine($"=== FLOOR CONNECTIVITY ANALYSIS ===");
                result.AppendLine($"Tolerance: {toleranceCm} cm");
                if (!string.IsNullOrEmpty(levelName))
                    result.AppendLine($"Level filter: {levelName}");
                result.AppendLine();

                Level filterLevel = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    filterLevel = FindLevelByName(levelName);
                }

                // Handle floor_details for specific floor
                if (analysisType.ToLower() == "floor_details" && !string.IsNullOrEmpty(floorId))
                {
                    return AnalyzeSpecificFloorConnections(floorId, toleranceFt, includeDetails);
                }

                // Get all floors
                var floorsCollector = new FilteredElementCollector(_document)
                    .OfCategory(BuiltInCategory.OST_Floors)
                    .WhereElementIsNotElementType();

                if (filterLevel != null)
                {
                    floorsCollector = floorsCollector.WherePasses(new ElementLevelFilter(filterLevel.Id));
                }

                var floors = floorsCollector.ToList();

                if (floors.Count == 0)
                {
                    return "No floors found in the project.";
                }

                // Get all walls and columns
                var walls = new FilteredElementCollector(_document)
                    .OfCategory(BuiltInCategory.OST_Walls)
                    .WhereElementIsNotElementType()
                    .ToList();

                var columns = new FilteredElementCollector(_document)
                    .OfCategory(BuiltInCategory.OST_StructuralColumns)
                    .WhereElementIsNotElementType()
                    .ToList();

                result.AppendLine($"Analyzing {floors.Count} floors against {walls.Count} walls and {columns.Count} columns...");
                result.AppendLine();

                // Analyze each floor
                var floorAnalysis = new List<(Element floor, int wallCount, int columnCount, List<Element> connectedWalls, List<Element> connectedColumns)>();

                foreach (var floor in floors)
                {
                    var floorBB = floor.get_BoundingBox(null);
                    if (floorBB == null) continue;

                    var connectedWalls = new List<Element>();
                    var connectedColumns = new List<Element>();

                    // Check walls connected to this floor
                    foreach (var wall in walls)
                    {
                        if (IsElementConnectedToFloor(wall, floorBB, toleranceFt))
                        {
                            connectedWalls.Add(wall);
                        }
                    }

                    // Check columns connected to this floor
                    foreach (var column in columns)
                    {
                        if (IsElementConnectedToFloor(column, floorBB, toleranceFt))
                        {
                            connectedColumns.Add(column);
                        }
                    }

                    floorAnalysis.Add((floor, connectedWalls.Count, connectedColumns.Count, connectedWalls, connectedColumns));
                }

                // Filter and display based on analysis type
                switch (analysisType.ToLower())
                {
                    case "orphan_floors":
                        var orphanFloors = floorAnalysis.Where(f => f.wallCount == 0 && f.columnCount == 0).ToList();
                        result.AppendLine($"▶ ORPHAN FLOORS (no walls or columns connected):");
                        result.AppendLine();

                        if (orphanFloors.Count == 0)
                        {
                            result.AppendLine("  ✅ No orphan floors found! All floors have at least one connection.");
                        }
                        else
                        {
                            result.AppendLine($"  ⚠️ Found {orphanFloors.Count} orphan floor(s):");
                            result.AppendLine();

                            foreach (var item in orphanFloors.Take(maxResults))
                            {
                                result.AppendLine($"    • Floor ID: {item.floor.Id.Value}");
                                result.AppendLine($"      Type: {GetElementTypeName(item.floor)}");
                                var bb = item.floor.get_BoundingBox(null);
                                if (bb != null)
                                {
                                    double areaM2 = (bb.Max.X - bb.Min.X) * (bb.Max.Y - bb.Min.Y) * 0.3048 * 0.3048;
                                    result.AppendLine($"      Approx Area: {areaM2:F2} m²");
                                }
                                result.AppendLine();
                            }
                        }
                        break;

                    case "low_support":
                        var lowSupportFloors = floorAnalysis
                            .Where(f => (f.wallCount + f.columnCount) < minConnections && (f.wallCount + f.columnCount) > 0)
                            .OrderBy(f => f.wallCount + f.columnCount)
                            .ToList();

                        result.AppendLine($"▶ FLOORS WITH LOW SUPPORT (less than {minConnections} connections):");
                        result.AppendLine();

                        if (lowSupportFloors.Count == 0)
                        {
                            result.AppendLine($"  ✅ All floors have at least {minConnections} connections.");
                        }
                        else
                        {
                            result.AppendLine($"  ⚠️ Found {lowSupportFloors.Count} floor(s) with low support:");
                            result.AppendLine();

                            foreach (var item in lowSupportFloors.Take(maxResults))
                            {
                                int totalConnections = item.wallCount + item.columnCount;
                                result.AppendLine($"    • Floor ID: {item.floor.Id.Value}");
                                result.AppendLine($"      Type: {GetElementTypeName(item.floor)}");
                                result.AppendLine($"      Connections: {totalConnections} ({item.wallCount} walls, {item.columnCount} columns)");
                                result.AppendLine();
                            }
                        }
                        break;

                    case "full_analysis":
                    default:
                        // Sort by total connections (ascending - show problematic first)
                        var sortedFloors = floorAnalysis.OrderBy(f => f.wallCount + f.columnCount).ToList();

                        result.AppendLine($"▶ FULL FLOOR CONNECTIVITY ANALYSIS:");
                        result.AppendLine();

                        // Statistics
                        int orphanCount = floorAnalysis.Count(f => f.wallCount == 0 && f.columnCount == 0);
                        int lowSupportCount = floorAnalysis.Count(f => (f.wallCount + f.columnCount) < minConnections);
                        double avgConnections = floorAnalysis.Average(f => f.wallCount + f.columnCount);

                        result.AppendLine($"  📊 Statistics:");
                        result.AppendLine($"     Total floors: {floors.Count}");
                        result.AppendLine($"     Orphan floors (0 connections): {orphanCount}");
                        result.AppendLine($"     Low support floors (<{minConnections}): {lowSupportCount}");
                        result.AppendLine($"     Average connections per floor: {avgConnections:F1}");
                        result.AppendLine();

                        if (includeDetails)
                        {
                            result.AppendLine($"  📋 Floor Details (sorted by connection count):");
                            result.AppendLine();

                            foreach (var item in sortedFloors.Take(maxResults))
                            {
                                int totalConnections = item.wallCount + item.columnCount;
                                string status = totalConnections == 0 ? "⛔ ORPHAN" :
                                                totalConnections < minConnections ? "⚠️ LOW" : "✅ OK";

                                result.AppendLine($"    {status} Floor ID: {item.floor.Id.Value}");
                                result.AppendLine($"       Walls: {item.wallCount}, Columns: {item.columnCount}");
                                result.AppendLine();
                            }
                        }
                        break;
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error analyzing floor connections: {ex.Message}";
            }
        }

        /// <summary>
        /// Analyzes connections for a specific floor by ID
        /// </summary>
        private string AnalyzeSpecificFloorConnections(string floorId, double toleranceFt, bool includeDetails)
        {
            try
            {
                if (!long.TryParse(floorId, out long id))
                {
                    return "Error: Invalid floor ID format.";
                }

                var floor = _document.GetElement(new ElementId(id));
                if (floor == null)
                {
                    return $"Error: Floor with ID {floorId} not found.";
                }

                var floorBB = floor.get_BoundingBox(null);
                if (floorBB == null)
                {
                    return "Error: Could not get floor bounding box.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== FLOOR CONNECTION DETAILS ===");
                result.AppendLine();
                result.AppendLine($"Floor ID: {floor.Id.Value}");
                result.AppendLine($"Type: {GetElementTypeName(floor)}");

                double areaM2 = (floorBB.Max.X - floorBB.Min.X) * (floorBB.Max.Y - floorBB.Min.Y) * 0.3048 * 0.3048;
                result.AppendLine($"Approx Area: {areaM2:F2} m²");
                result.AppendLine();

                // Get all walls and columns
                var walls = new FilteredElementCollector(_document)
                    .OfCategory(BuiltInCategory.OST_Walls)
                    .WhereElementIsNotElementType()
                    .ToList();

                var columns = new FilteredElementCollector(_document)
                    .OfCategory(BuiltInCategory.OST_StructuralColumns)
                    .WhereElementIsNotElementType()
                    .ToList();

                var connectedWalls = new List<Element>();
                var connectedColumns = new List<Element>();

                foreach (var wall in walls)
                {
                    if (IsElementConnectedToFloor(wall, floorBB, toleranceFt))
                    {
                        connectedWalls.Add(wall);
                    }
                }

                foreach (var column in columns)
                {
                    if (IsElementConnectedToFloor(column, floorBB, toleranceFt))
                    {
                        connectedColumns.Add(column);
                    }
                }

                result.AppendLine($"▶ CONNECTED WALLS: {connectedWalls.Count}");
                if (includeDetails && connectedWalls.Count > 0)
                {
                    result.AppendLine();
                    foreach (var wall in connectedWalls.Take(20))
                    {
                        result.AppendLine($"    • Wall ID: {wall.Id.Value} - {GetElementTypeName(wall)}");
                    }
                    if (connectedWalls.Count > 20)
                    {
                        result.AppendLine($"    ... and {connectedWalls.Count - 20} more walls");
                    }
                }
                result.AppendLine();

                result.AppendLine($"▶ CONNECTED COLUMNS: {connectedColumns.Count}");
                if (includeDetails && connectedColumns.Count > 0)
                {
                    result.AppendLine();
                    foreach (var column in connectedColumns.Take(20))
                    {
                        result.AppendLine($"    • Column ID: {column.Id.Value} - {GetElementTypeName(column)}");
                    }
                    if (connectedColumns.Count > 20)
                    {
                        result.AppendLine($"    ... and {connectedColumns.Count - 20} more columns");
                    }
                }
                result.AppendLine();

                int totalConnections = connectedWalls.Count + connectedColumns.Count;
                if (totalConnections == 0)
                {
                    result.AppendLine("⛔ STATUS: ORPHAN FLOOR - No walls or columns connected!");
                }
                else if (totalConnections < 3)
                {
                    result.AppendLine($"⚠️ STATUS: LOW SUPPORT - Only {totalConnections} connection(s)");
                }
                else
                {
                    result.AppendLine($"✅ STATUS: OK - {totalConnections} connections");
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error analyzing floor: {ex.Message}";
            }
        }

        /// <summary>
        /// Checks if an element (wall/column) is connected to a floor
        /// </summary>
        private bool IsElementConnectedToFloor(Element element, BoundingBoxXYZ floorBB, double tolerance)
        {
            try
            {
                var elemBB = element.get_BoundingBox(null);
                if (elemBB == null) return false;

                // Check if element's base or top is near the floor's elevation
                double floorTop = floorBB.Max.Z;
                double floorBottom = floorBB.Min.Z;

                bool zConnected = (Math.Abs(elemBB.Min.Z - floorTop) < tolerance) ||
                                  (Math.Abs(elemBB.Max.Z - floorBottom) < tolerance) ||
                                  (Math.Abs(elemBB.Min.Z - floorBottom) < tolerance) ||
                                  (Math.Abs(elemBB.Max.Z - floorTop) < tolerance) ||
                                  (elemBB.Min.Z <= floorTop + tolerance && elemBB.Max.Z >= floorBottom - tolerance);

                if (!zConnected) return false;

                // Check XY overlap
                bool xOverlap = elemBB.Max.X >= floorBB.Min.X - tolerance && elemBB.Min.X <= floorBB.Max.X + tolerance;
                bool yOverlap = elemBB.Max.Y >= floorBB.Min.Y - tolerance && elemBB.Min.Y <= floorBB.Max.Y + tolerance;

                return xOverlap && yOverlap;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Get all openings (doors and windows) in a specific wall
        /// </summary>
        public string GetWallOpenings(string wallId, bool includeDetails = true)
        {
            try
            {
                var result = new StringBuilder();

                // Find the wall
                if (!int.TryParse(wallId, out int wallIdInt))
                {
                    return $"Error: Invalid wall ID '{wallId}'. Must be a numeric ID.";
                }

                var wall = _document.GetElement(new ElementId(wallIdInt)) as Wall;
                if (wall == null)
                {
                    return $"Error: Wall with ID {wallId} not found.";
                }

                result.AppendLine($"OPENINGS IN WALL ID {wallId}:");
                result.AppendLine($"Wall Type: {GetElementTypeName(wall)}");

                var wallLevelId = wall.LevelId;
                var wallLevel = wallLevelId != null && wallLevelId != ElementId.InvalidElementId
                    ? _document.GetElement(wallLevelId) as Level
                    : null;
                result.AppendLine($"Level: {wallLevel?.Name ?? "Unknown"}");
                result.AppendLine();

                // Get wall curve and length for position calculations
                var wallLocation = wall.Location as LocationCurve;
                double wallLength = 0;
                if (wallLocation != null)
                {
                    wallLength = wallLocation.Curve.Length * 304.8; // Convert to mm
                    result.AppendLine($"Wall Length: {wallLength:F0} mm");
                }
                result.AppendLine();

                // Collect all doors, windows, and generic openings
                var doors = new FilteredElementCollector(_document)
                    .OfCategory(BuiltInCategory.OST_Doors)
                    .WhereElementIsNotElementType()
                    .Cast<FamilyInstance>()
                    .Where(fi => fi.Host?.Id == wall.Id)
                    .ToList();

                var windows = new FilteredElementCollector(_document)
                    .OfCategory(BuiltInCategory.OST_Windows)
                    .WhereElementIsNotElementType()
                    .Cast<FamilyInstance>()
                    .Where(fi => fi.Host?.Id == wall.Id)
                    .ToList();

                // Generic openings (wall openings without doors/windows)
                var genericOpenings = new List<Opening>();
                try
                {
                    var wallOpenings = wall.FindInserts(true, true, true, true);
                    foreach (ElementId openingId in wallOpenings)
                    {
                        var opening = _document.GetElement(openingId) as Opening;
                        if (opening != null && opening.IsRectBoundary)
                        {
                            genericOpenings.Add(opening);
                        }
                    }
                }
                catch { }

                int totalOpenings = doors.Count + windows.Count + genericOpenings.Count;

                if (totalOpenings == 0)
                {
                    result.AppendLine("✅ No openings found in this wall.");
                    return result.ToString();
                }

                result.AppendLine($"SUMMARY: {totalOpenings} opening(s) - {doors.Count} door(s), {windows.Count} window(s), {genericOpenings.Count} generic opening(s)");
                result.AppendLine();

                // List doors
                if (doors.Count > 0)
                {
                    result.AppendLine($"▶ DOORS ({doors.Count}):");
                    result.AppendLine();

                    foreach (var door in doors)
                    {
                        result.AppendLine($"  • Door ID: {door.Id.Value}");

                        if (includeDetails)
                        {
                            result.AppendLine($"    Type: {GetElementTypeName(door)}");

                            // Get door dimensions
                            var widthParam = door.get_Parameter(BuiltInParameter.DOOR_WIDTH);
                            var heightParam = door.get_Parameter(BuiltInParameter.DOOR_HEIGHT);

                            if (widthParam != null && heightParam != null)
                            {
                                double width = widthParam.AsDouble() * 304.8; // to mm
                                double height = heightParam.AsDouble() * 304.8; // to mm
                                result.AppendLine($"    Dimensions: {width:F0}mm (W) x {height:F0}mm (H)");
                            }

                            // Get position along wall
                            if (wallLocation != null && door.Location is LocationPoint doorLoc)
                            {
                                var wallCurve = wallLocation.Curve;
                                var doorPoint = doorLoc.Point;
                                var projection = wallCurve.Project(doorPoint);
                                if (projection != null)
                                {
                                    double distanceFromStart = projection.Parameter * wallCurve.Length * 304.8;
                                    result.AppendLine($"    Position: {distanceFromStart:F0}mm from wall start");
                                }
                            }

                            result.AppendLine();
                        }
                    }
                }

                // List windows
                if (windows.Count > 0)
                {
                    result.AppendLine($"▶ WINDOWS ({windows.Count}):");
                    result.AppendLine();

                    foreach (var window in windows)
                    {
                        result.AppendLine($"  • Window ID: {window.Id.Value}");

                        if (includeDetails)
                        {
                            result.AppendLine($"    Type: {GetElementTypeName(window)}");

                            // Get window dimensions
                            var widthParam = window.get_Parameter(BuiltInParameter.WINDOW_WIDTH);
                            var heightParam = window.get_Parameter(BuiltInParameter.WINDOW_HEIGHT);
                            var sillParam = window.get_Parameter(BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM);

                            if (widthParam != null && heightParam != null)
                            {
                                double width = widthParam.AsDouble() * 304.8; // to mm
                                double height = heightParam.AsDouble() * 304.8; // to mm
                                result.AppendLine($"    Dimensions: {width:F0}mm (W) x {height:F0}mm (H)");

                                if (sillParam != null)
                                {
                                    double sillHeight = sillParam.AsDouble() * 304.8;
                                    result.AppendLine($"    Sill Height: {sillHeight:F0}mm");
                                }
                            }

                            // Get position along wall
                            if (wallLocation != null && window.Location is LocationPoint winLoc)
                            {
                                var wallCurve = wallLocation.Curve;
                                var winPoint = winLoc.Point;
                                var projection = wallCurve.Project(winPoint);
                                if (projection != null)
                                {
                                    double distanceFromStart = projection.Parameter * wallCurve.Length * 304.8;
                                    result.AppendLine($"    Position: {distanceFromStart:F0}mm from wall start");
                                }
                            }

                            result.AppendLine();
                        }
                    }
                }

                // List generic openings
                if (genericOpenings.Count > 0)
                {
                    result.AppendLine($"▶ GENERIC OPENINGS ({genericOpenings.Count}):");
                    result.AppendLine();

                    foreach (var opening in genericOpenings)
                    {
                        result.AppendLine($"  • Opening ID: {opening.Id.Value}");

                        if (includeDetails)
                        {
                            try
                            {
                                var boundary = opening.BoundaryCurves;
                                if (boundary != null && boundary.Size > 0)
                                {
                                    // Try to calculate opening dimensions
                                    double minX = double.MaxValue, maxX = double.MinValue;
                                    double minY = double.MaxValue, maxY = double.MinValue;
                                    double minZ = double.MaxValue, maxZ = double.MinValue;

                                    foreach (Curve curve in boundary)
                                    {
                                        var start = curve.GetEndPoint(0);
                                        var end = curve.GetEndPoint(1);

                                        minX = Math.Min(minX, Math.Min(start.X, end.X));
                                        maxX = Math.Max(maxX, Math.Max(start.X, end.X));
                                        minY = Math.Min(minY, Math.Min(start.Y, end.Y));
                                        maxY = Math.Max(maxY, Math.Max(start.Y, end.Y));
                                        minZ = Math.Min(minZ, Math.Min(start.Z, end.Z));
                                        maxZ = Math.Max(maxZ, Math.Max(start.Z, end.Z));
                                    }

                                    double width = Math.Max(maxX - minX, maxY - minY) * 304.8;  // to mm
                                    double height = (maxZ - minZ) * 304.8;  // to mm

                                    if (width > 1 && height > 1)
                                    {
                                        result.AppendLine($"    Dimensions: {width:F0}mm (W) x {height:F0}mm (H)");
                                    }
                                }
                            }
                            catch { }

                            result.AppendLine();
                        }
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error getting wall openings: {ex.Message}";
            }
        }

        /// <summary>
        /// Analyze openings in all walls, or walls on a specific level
        /// </summary>
        public string AnalyzeWallOpenings(string levelName = null, string wallFunction = null, bool includeDetails = true)
        {
            try
            {
                var result = new StringBuilder();

                result.AppendLine("WALL OPENINGS ANALYSIS");
                result.AppendLine("===================");

                if (!string.IsNullOrEmpty(levelName))
                {
                    result.AppendLine($"Level: {levelName}");
                }
                if (!string.IsNullOrEmpty(wallFunction))
                {
                    result.AppendLine($"Wall Function: {wallFunction}");
                }
                result.AppendLine();

                // Get walls
                var wallsCollector = new FilteredElementCollector(_document)
                    .OfClass(typeof(Wall))
                    .WhereElementIsNotElementType();

                // Filter by level if specified
                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = new FilteredElementCollector(_document)
                        .OfClass(typeof(Level))
                        .Cast<Level>()
                        .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));

                    if (level == null)
                    {
                        return $"Error: Level '{levelName}' not found.";
                    }

                    wallsCollector = wallsCollector.WherePasses(new ElementLevelFilter(level.Id));
                }

                var walls = wallsCollector.Cast<Wall>().ToList();

                // Filter by function if specified
                if (!string.IsNullOrEmpty(wallFunction))
                {
                    bool isArchitectural = wallFunction.Equals("architectural", StringComparison.OrdinalIgnoreCase) ||
                                         wallFunction.Contains("ארכיטקטוני");
                    bool isStructural = wallFunction.Equals("structural", StringComparison.OrdinalIgnoreCase) ||
                                      wallFunction.Contains("קונסטרוקט");

                    if (isArchitectural || isStructural)
                    {
                        walls = walls.Where(w => IsStructuralWall(w) == isStructural).ToList();
                    }
                }

                if (walls.Count == 0)
                {
                    result.AppendLine("No walls found matching the criteria.");
                    return result.ToString();
                }

                // Analyze each wall by checking inserts directly
                var wallsWithOpenings = new List<(Wall wall, int doorCount, int windowCount, int genericCount, double length)>();
                var wallsWithoutOpenings = new List<(Wall wall, double length)>();

                foreach (var wall in walls)
                {
                    int doorsInWall = 0;
                    int windowsInWall = 0;
                    int genericOpenings = 0;

                    try
                    {
                        // Use FindInserts to get all inserts in this wall
                        var inserts = wall.FindInserts(true, true, true, true);

                        foreach (ElementId insertId in inserts)
                        {
                            var insert = _document.GetElement(insertId);
                            if (insert == null) continue;

                            // Check the category of the insert
                            var category = insert.Category;
                            if (category != null)
                            {
                                if (category.Id.Value == (int)BuiltInCategory.OST_Doors)
                                {
                                    doorsInWall++;
                                }
                                else if (category.Id.Value == (int)BuiltInCategory.OST_Windows)
                                {
                                    windowsInWall++;
                                }
                                else if (insert is Opening)
                                {
                                    genericOpenings++;
                                }
                            }
                            else if (insert is Opening)
                            {
                                genericOpenings++;
                            }
                        }
                    }
                    catch { }

                    var wallLocation = wall.Location as LocationCurve;
                    double wallLength = 0;
                    if (wallLocation != null)
                    {
                        wallLength = wallLocation.Curve.Length * 304.8; // to mm
                    }

                    int totalOpeningsInWall = doorsInWall + windowsInWall + genericOpenings;

                    if (totalOpeningsInWall > 0)
                    {
                        wallsWithOpenings.Add((wall, doorsInWall, windowsInWall, genericOpenings, wallLength));
                    }
                    else
                    {
                        wallsWithoutOpenings.Add((wall, wallLength));
                    }
                }

                // Calculate totals
                int totalDoors = wallsWithOpenings.Sum(w => w.doorCount);
                int totalWindows = wallsWithOpenings.Sum(w => w.windowCount);
                int totalGeneric = wallsWithOpenings.Sum(w => w.genericCount);

                // Summary
                result.AppendLine($"SUMMARY:");
                result.AppendLine($"  Total Walls Analyzed: {walls.Count}");
                result.AppendLine($"  Walls with Openings: {wallsWithOpenings.Count}");
                result.AppendLine($"  Walls without Openings: {wallsWithoutOpenings.Count}");
                result.AppendLine($"  Total Doors: {totalDoors}");
                result.AppendLine($"  Total Windows: {totalWindows}");
                result.AppendLine($"  Total Generic Openings: {totalGeneric}");
                result.AppendLine();

                // Walls with openings
                if (wallsWithOpenings.Count > 0)
                {
                    result.AppendLine($"▶ WALLS WITH OPENINGS ({wallsWithOpenings.Count}):");
                    result.AppendLine();

                    // Sort by total openings count (descending)
                    var sortedWalls = wallsWithOpenings
                        .OrderByDescending(w => w.doorCount + w.windowCount + w.genericCount)
                        .ToList();

                    foreach (var (wall, doorCount, windowCount, genericCount, length) in sortedWalls)
                    {
                        int totalOpenings = doorCount + windowCount + genericCount;
                        result.AppendLine($"  • Wall ID: {wall.Id.Value}");

                        if (includeDetails)
                        {
                            result.AppendLine($"    Type: {GetElementTypeName(wall)}");

                            var levelId = wall.LevelId;
                            var level = levelId != null && levelId != ElementId.InvalidElementId
                                ? _document.GetElement(levelId) as Level
                                : null;
                            result.AppendLine($"    Level: {level?.Name ?? "Unknown"}");
                            result.AppendLine($"    Length: {length:F0}mm");

                            var openingDetails = new List<string>();
                            if (doorCount > 0) openingDetails.Add($"{doorCount} door(s)");
                            if (windowCount > 0) openingDetails.Add($"{windowCount} window(s)");
                            if (genericCount > 0) openingDetails.Add($"{genericCount} generic opening(s)");

                            result.AppendLine($"    Openings: {totalOpenings} ({string.Join(", ", openingDetails)})");

                            // Calculate opening density
                            if (length > 0)
                            {
                                double openingDensity = totalOpenings / (length / 1000.0); // openings per meter
                                result.AppendLine($"    Density: {openingDensity:F2} openings/meter");
                            }
                        }
                        else
                        {
                            result.AppendLine($"    {totalOpenings} opening(s): {doorCount} door(s), {windowCount} window(s)");
                        }

                        result.AppendLine();
                    }
                }

                // Walls without openings
                if (wallsWithoutOpenings.Count > 0)
                {
                    result.AppendLine($"▶ WALLS WITHOUT OPENINGS ({wallsWithoutOpenings.Count}):");
                    result.AppendLine();

                    double totalLengthNoOpenings = wallsWithoutOpenings.Sum(w => w.length);
                    result.AppendLine($"  Total Length: {totalLengthNoOpenings:F0}mm ({totalLengthNoOpenings / 1000:F1}m)");
                    result.AppendLine();

                    if (includeDetails)
                    {
                        // Show first 10 walls without openings
                        foreach (var (wall, length) in wallsWithoutOpenings.Take(10))
                        {
                            result.AppendLine($"  • Wall ID: {wall.Id.Value}");
                            result.AppendLine($"    Type: {GetElementTypeName(wall)}");

                            var levelId = wall.LevelId;
                            var level = levelId != null && levelId != ElementId.InvalidElementId
                                ? _document.GetElement(levelId) as Level
                                : null;
                            result.AppendLine($"    Level: {level?.Name ?? "Unknown"}");
                            result.AppendLine($"    Length: {length:F0}mm");
                            result.AppendLine();
                        }

                        if (wallsWithoutOpenings.Count > 10)
                        {
                            result.AppendLine($"  ... and {wallsWithoutOpenings.Count - 10} more walls");
                            result.AppendLine();
                        }
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error analyzing wall openings: {ex.Message}";
            }
        }

        /// <summary>
        /// Get all openings (doors or windows) by type, optionally filtered by level
        /// </summary>
        public string GetOpeningsByType(string openingType, string levelName = null, bool includeDetails = true, int limit = 50)
        {
            try
            {
                var result = new StringBuilder();

                bool isDoor = openingType.Equals("door", StringComparison.OrdinalIgnoreCase) ||
                            openingType.Equals("doors", StringComparison.OrdinalIgnoreCase) ||
                            openingType.Contains("דלת");

                bool isWindow = openingType.Equals("window", StringComparison.OrdinalIgnoreCase) ||
                              openingType.Equals("windows", StringComparison.OrdinalIgnoreCase) ||
                              openingType.Contains("חלון");

                if (!isDoor && !isWindow)
                {
                    return $"Error: Invalid opening type '{openingType}'. Must be 'door' or 'window'.";
                }

                string typeLabel = isDoor ? "DOORS" : "WINDOWS";
                BuiltInCategory category = isDoor ? BuiltInCategory.OST_Doors : BuiltInCategory.OST_Windows;

                result.AppendLine($"{typeLabel} IN PROJECT");
                result.AppendLine("===================");

                if (!string.IsNullOrEmpty(levelName))
                {
                    result.AppendLine($"Level: {levelName}");
                }
                result.AppendLine();

                // Get openings
                var openingsCollector = new FilteredElementCollector(_document)
                    .OfCategory(category)
                    .WhereElementIsNotElementType();

                // Filter by level if specified
                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = new FilteredElementCollector(_document)
                        .OfClass(typeof(Level))
                        .Cast<Level>()
                        .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));

                    if (level == null)
                    {
                        return $"Error: Level '{levelName}' not found.";
                    }

                    openingsCollector = openingsCollector.WherePasses(new ElementLevelFilter(level.Id));
                }

                var openings = openingsCollector.Cast<FamilyInstance>().ToList();

                if (openings.Count == 0)
                {
                    result.AppendLine($"No {typeLabel.ToLower()} found.");
                    return result.ToString();
                }

                // Group by type
                var groupedByType = openings.GroupBy(o => GetElementTypeName(o));

                result.AppendLine($"SUMMARY:");
                result.AppendLine($"  Total {typeLabel}: {openings.Count}");
                result.AppendLine($"  Types: {groupedByType.Count()}");
                result.AppendLine();

                // Group by host wall
                var withHost = openings.Where(o => o.Host != null).ToList();
                var withoutHost = openings.Where(o => o.Host == null).ToList();

                result.AppendLine($"  Hosted in Walls: {withHost.Count}");
                result.AppendLine($"  Not Hosted: {withoutHost.Count}");
                result.AppendLine();

                // Show by type
                result.AppendLine($"▶ BY TYPE:");
                result.AppendLine();

                foreach (var typeGroup in groupedByType.OrderByDescending(g => g.Count()))
                {
                    result.AppendLine($"  • {typeGroup.Key}: {typeGroup.Count()} instance(s)");

                    if (includeDetails)
                    {
                        int shown = 0;
                        foreach (var opening in typeGroup.Take(5))
                        {
                            result.AppendLine($"    - ID: {opening.Id.Value}");

                            var host = opening.Host as Wall;
                            if (host != null)
                            {
                                result.AppendLine($"      Host Wall: {host.Id.Value} ({GetElementTypeName(host)})");
                            }
                            else
                            {
                                result.AppendLine($"      Host Wall: None (orphaned)");
                            }

                            var openingLevelId = opening.LevelId;
                            var openingLevel = openingLevelId != null && openingLevelId != ElementId.InvalidElementId
                                ? _document.GetElement(openingLevelId) as Level
                                : null;
                            result.AppendLine($"      Level: {openingLevel?.Name ?? "Unknown"}");

                            shown++;
                        }

                        if (typeGroup.Count() > 5)
                        {
                            result.AppendLine($"    ... and {typeGroup.Count() - 5} more");
                        }

                        result.AppendLine();
                    }
                }

                // Show orphaned openings if any
                if (withoutHost.Count > 0)
                {
                    result.AppendLine($"⚠️ ORPHANED {typeLabel} (NOT HOSTED IN WALLS):");
                    result.AppendLine();

                    foreach (var orphan in withoutHost.Take(10))
                    {
                        result.AppendLine($"  • ID: {orphan.Id.Value}");
                        result.AppendLine($"    Type: {GetElementTypeName(orphan)}");

                        var orphanLevelId = orphan.LevelId;
                        var orphanLevel = orphanLevelId != null && orphanLevelId != ElementId.InvalidElementId
                            ? _document.GetElement(orphanLevelId) as Level
                            : null;
                        result.AppendLine($"    Level: {orphanLevel?.Name ?? "Unknown"}");
                        result.AppendLine();
                    }

                    if (withoutHost.Count > 10)
                    {
                        result.AppendLine($"  ... and {withoutHost.Count - 10} more orphaned {typeLabel.ToLower()}");
                        result.AppendLine();
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error getting openings by type: {ex.Message}";
            }
        }
    }
}
