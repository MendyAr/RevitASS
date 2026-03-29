using Autodesk.Revit.DB;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Structor.Commands.Modification
{
    /// <summary>
    /// Handles floor modification operations in Revit
    /// </summary>
    public class FloorModifier
    {
        private readonly Document _doc;

        public FloorModifier(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Splits a multi-loop floor into separate floor elements.
        /// Each separate boundary loop becomes its own floor element,
        /// while nested loops remain as holes.
        /// </summary>
        public string SplitMultiLoopFloor(string floorIdStr)
        {
            try
            {
                if (!long.TryParse(floorIdStr, out long floorIdValue))
                    return $"Error: Invalid floor ID '{floorIdStr}'";

                ElementId floorId = new ElementId(floorIdValue);
                Floor floor = _doc.GetElement(floorId) as Floor;

                if (floor == null)
                    return $"Error: Floor with ID {floorIdStr} not found";

                // Get the floor's sketch
                Sketch sketch = _doc.GetElement(floor.SketchId) as Sketch;
                if (sketch == null)
                    return $"Error: Could not get sketch for floor {floorIdStr}. Note: Only non-in-place floors with sketches can be split.";

                // Get the profile (list of curve arrays)
                CurveArrArray profile = sketch.Profile;
                if (profile == null || profile.Size <= 1)
                    return $"Error: Floor {floorIdStr} does not have multiple loops to split";

                // Convert CurveArrays to CurveLoops for easier geometric analysis
                List<CurveLoop> allLoops = new List<CurveLoop>();
                foreach (CurveArray curveArray in profile)
                {
                    List<Curve> curves = new List<Curve>();
                    foreach (Curve curve in curveArray)
                    {
                        curves.Add(curve);
                    }
                    allLoops.Add(CurveLoop.Create(curves));
                }

                // Analyze loops to separate outer boundaries from holes
                var loopAnalysis = AnalyzeLoopsGeometric(allLoops);

                if (loopAnalysis.OuterLoops.Count <= 1 && allLoops.Count > 1)
                {
                    return $"Info: Floor {floorIdStr} has multiple loops, but they are nested (holes). No splitting required.";
                }

                if (loopAnalysis.OuterLoops.Count == 0)
                    return $"Error: No outer loops found in floor {floorIdStr}";

                // Get floor properties for creating new floors
                Level level = _doc.GetElement(floor.LevelId) as Level;
                FloorType floorType = _doc.GetElement(floor.FloorType.Id) as FloorType;

                if (level == null || floorType == null)
                    return $"Error: Could not get level or floor type for floor {floorIdStr}";

                List<ElementId> newFloorIds = new List<ElementId>();

                using (Transaction trans = new Transaction(_doc, "Split Multi-Loop Floor"))
                {
                    trans.Start();

                    // Create new floors for each outer loop with its holes
                    foreach (var outerLoopInfo in loopAnalysis.OuterLoops)
                    {
                        List<CurveLoop> curveLoopsForNewFloor = new List<CurveLoop>();
                        curveLoopsForNewFloor.Add(outerLoopInfo.OuterLoop);
                        curveLoopsForNewFloor.AddRange(outerLoopInfo.Holes);

                        // Create the new floor
                        Floor newFloor = Floor.Create(_doc, curveLoopsForNewFloor, floorType.Id, level.Id);

                        if (newFloor != null)
                        {
                            // Copy instance parameters
                            CopyInstanceParameters(floor, newFloor);
                            newFloorIds.Add(newFloor.Id);
                        }
                    }

                    // Delete the original floor
                    _doc.Delete(floorId);

                    trans.Commit();
                }

                return $"Successfully split floor {floorIdStr} into {newFloorIds.Count} separate floor elements. Parameters were copied from the original floor.";
            }
            catch (Exception ex)
            {
                return $"Error splitting multi-loop floor {floorIdStr}: {ex.Message}";
            }
        }

        /// <summary>
        /// Analyzes loops using geometric containment to distinguish outer boundaries from holes.
        /// </summary>
        private LoopAnalysisResult AnalyzeLoopsGeometric(List<CurveLoop> loops)
        {
            var result = new LoopAnalysisResult();
            var loopGeometries = loops.Select(l => new LoopGeometry(l)).ToList();

            // Sort by area descending so we process larger loops (potential containers) first
            loopGeometries = loopGeometries.OrderByDescending(lg => lg.Area).ToList();

            HashSet<int> holeIndices = new HashSet<int>();

            for (int i = 0; i < loopGeometries.Count; i++)
            {
                if (holeIndices.Contains(i)) continue;

                var outerLoop = loopGeometries[i];
                var outerLoopInfo = new OuterLoopInfo { OuterLoop = outerLoop.Loop };

                for (int j = i + 1; j < loopGeometries.Count; j++)
                {
                    if (holeIndices.Contains(j)) continue;

                    var potentialHole = loopGeometries[j];

                    // Check if potentialHole is inside outerLoop
                    // Simple bounding box check first, then more precise if needed
                    if (IsContained(outerLoop.BoundingBox, potentialHole.BoundingBox))
                    {
                        outerLoopInfo.Holes.Add(potentialHole.Loop);
                        holeIndices.Add(j);
                    }
                }

                result.OuterLoops.Add(outerLoopInfo);
            }

            return result;
        }

        private bool IsContained(BoundingBoxXYZ outer, BoundingBoxXYZ inner)
        {
            const double tol = 0.001; // feet
            return inner.Min.X >= outer.Min.X - tol &&
                   inner.Max.X <= outer.Max.X + tol &&
                   inner.Min.Y >= outer.Min.Y - tol &&
                   inner.Max.Y <= outer.Max.Y + tol;
        }

        /// <summary>
        /// Copies instance parameters from source element to target element.
        /// </summary>
        private void CopyInstanceParameters(Element source, Element target)
        {
            foreach (Parameter sourceParam in source.Parameters)
            {
                if (sourceParam.IsReadOnly || !sourceParam.HasValue) continue;

                // Skip parameters that are handled by creation or shouldn't be copied
                if (sourceParam.Definition.Name == "Level" ||
                    sourceParam.Definition.Name == "Type" ||
                    sourceParam.Id.Value == (long)BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM ||
                    sourceParam.Id.Value == (long)BuiltInParameter.ELEM_PARTITION_PARAM) // Workset is handled separately
                    continue;

                Parameter targetParam = target.get_Parameter(sourceParam.Definition);
                if (targetParam != null && !targetParam.IsReadOnly)
                {
                    switch (sourceParam.StorageType)
                    {
                        case StorageType.Double:
                            targetParam.Set(sourceParam.AsDouble());
                            break;
                        case StorageType.ElementId:
                            targetParam.Set(sourceParam.AsElementId());
                            break;
                        case StorageType.Integer:
                            targetParam.Set(sourceParam.AsInteger());
                            break;
                        case StorageType.String:
                            targetParam.Set(sourceParam.AsString());
                            break;
                    }
                }
            }

            // Handle special parameters
            
            // 1. Height Offset
            Parameter sourceOffset = source.get_Parameter(BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM);
            Parameter targetOffset = target.get_Parameter(BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM);
            if (sourceOffset != null && targetOffset != null && !targetOffset.IsReadOnly)
            {
                targetOffset.Set(sourceOffset.AsDouble());
            }

            // 2. Workset
            Parameter sourceWorkset = source.get_Parameter(BuiltInParameter.ELEM_PARTITION_PARAM);
            Parameter targetWorkset = target.get_Parameter(BuiltInParameter.ELEM_PARTITION_PARAM);
            if (sourceWorkset != null && targetWorkset != null && !targetWorkset.IsReadOnly)
            {
                targetWorkset.Set(sourceWorkset.AsInteger());
            }
        }

        private class LoopGeometry
        {
            public CurveLoop Loop { get; }
            public BoundingBoxXYZ BoundingBox { get; }
            public double Area { get; }

            public LoopGeometry(CurveLoop loop)
            {
                Loop = loop;
                BoundingBox = GetBoundingBox(loop);
                Area = BoundingBox.Max.X - BoundingBox.Min.X * (BoundingBox.Max.Y - BoundingBox.Min.Y); // Rough area for sorting
            }

            private BoundingBoxXYZ GetBoundingBox(CurveLoop loop)
            {
                double minX = double.MaxValue, maxX = double.MinValue;
                double minY = double.MaxValue, maxY = double.MinValue;
                double minZ = double.MaxValue, maxZ = double.MinValue;

                foreach (Curve curve in loop)
                {
                    for (int i = 0; i <= 1; i++)
                    {
                        XYZ p = curve.GetEndPoint(i);
                        minX = Math.Min(minX, p.X);
                        maxX = Math.Max(maxX, p.X);
                        minY = Math.Min(minY, p.Y);
                        maxY = Math.Max(maxY, p.Y);
                        minZ = Math.Min(minZ, p.Z);
                        maxZ = Math.Max(maxZ, p.Z);
                    }
                }

                return new BoundingBoxXYZ { Min = new XYZ(minX, minY, minZ), Max = new XYZ(maxX, maxY, maxZ) };
            }
        }

        private class OuterLoopInfo
        {
            public CurveLoop OuterLoop { get; set; }
            public List<CurveLoop> Holes { get; set; } = new List<CurveLoop>();
        }

        private class LoopAnalysisResult
        {
            public List<OuterLoopInfo> OuterLoops { get; set; } = new List<OuterLoopInfo>();
        }
    }
}
