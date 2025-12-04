using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Elements
{
    /// <summary>
    /// Provides methods for finding elements by their dimensions
    /// </summary>
    public class ElementDimensionsProvider
    {
        private readonly Document _doc;

        public ElementDimensionsProvider(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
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
                FilteredElementCollector collector = new FilteredElementCollector(_doc)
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
                    result.AppendLine($"No {displayCategoryName} found matching the specified dimensions.");
                    return result.ToString();
                }

                result.AppendLine($"Found {matchingElements.Count} element(s) matching criteria:");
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
        public (double height, double width)? GetElementDimensions(Element element, BuiltInCategory category)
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

                            // === METHOD 3: Geometry analysis ===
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
                                                var bb = solid.GetBoundingBox();
                                                if (bb != null)
                                                {
                                                    var size = bb.Max - bb.Min;
                                                    if (category == BuiltInCategory.OST_StructuralFraming)
                                                    {
                                                        if (height == 0) height = size.Z;
                                                        if (width == 0) width = Math.Min(size.X, size.Y);
                                                    }
                                                    else // Columns
                                                    {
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

                            // === METHOD 4: Bounding box fallback ===
                            if (height == 0 || width == 0)
                            {
                                var bb = element.get_BoundingBox(null);
                                if (bb != null)
                                {
                                    var size = bb.Max - bb.Min;

                                    if (category == BuiltInCategory.OST_StructuralFraming)
                                    {
                                        if (height == 0) height = size.Z;
                                        if (width == 0) width = Math.Min(size.X, size.Y);
                                    }
                                    else // Columns
                                    {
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
                            double wallHeight = 0;
                            var wallType = wall.WallType;

                            // === GET WALL THICKNESS ===
                            var widthParam = wallType?.get_Parameter(BuiltInParameter.WALL_ATTR_WIDTH_PARAM);
                            if (widthParam != null && widthParam.HasValue)
                                thickness = widthParam.AsDouble();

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

                            if (thickness == 0)
                            {
                                var bb = wall.get_BoundingBox(null);
                                if (bb != null)
                                {
                                    double xSize = bb.Max.X - bb.Min.X;
                                    double ySize = bb.Max.Y - bb.Min.Y;
                                    thickness = Math.Min(xSize, ySize);
                                }
                            }

                            // === GET WALL HEIGHT ===
                            var heightParam = wall.get_Parameter(BuiltInParameter.WALL_USER_HEIGHT_PARAM);
                            if (heightParam != null && heightParam.HasValue)
                                wallHeight = heightParam.AsDouble();

                            if (wallHeight == 0)
                            {
                                string[] heightNames = { "Unconnected Height", "Height", "גובה" };
                                foreach (var name in heightNames)
                                {
                                    var param = wall.LookupParameter(name);
                                    if (param != null && param.HasValue && param.StorageType == StorageType.Double)
                                    {
                                        wallHeight = param.AsDouble();
                                        if (wallHeight > 0) break;
                                    }
                                }
                            }

                            if (wallHeight == 0)
                            {
                                var bb = wall.get_BoundingBox(null);
                                if (bb != null)
                                {
                                    wallHeight = bb.Max.Z - bb.Min.Z;
                                }
                            }

                            if (thickness > 0)
                                return (wallHeight, thickness);
                        }
                        break;

                    case BuiltInCategory.OST_Floors: // Floors
                        if (element is Floor floor)
                        {
                            double thickness = 0;

                            var floorType = _doc.GetElement(floor.GetTypeId()) as FloorType;
                            if (floorType != null)
                            {
                                var thicknessParam = floorType.get_Parameter(BuiltInParameter.FLOOR_ATTR_THICKNESS_PARAM);
                                if (thicknessParam != null && thicknessParam.HasValue)
                                    thickness = thicknessParam.AsDouble();

                                if (thickness == 0)
                                {
                                    var defaultThickness = floorType.LookupParameter("Default Thickness") ??
                                                           floorType.LookupParameter("Thickness") ??
                                                           floorType.LookupParameter("עובי");
                                    if (defaultThickness != null && defaultThickness.HasValue)
                                        thickness = defaultThickness.AsDouble();
                                }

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

                            if (thickness == 0)
                            {
                                var bb = element.get_BoundingBox(null);
                                if (bb != null)
                                {
                                    thickness = bb.Max.Z - bb.Min.Z;
                                }
                            }

                            if (thickness > 0)
                                return (thickness, thickness);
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
        public string GetElementTypeName(Element element)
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
    }
}
