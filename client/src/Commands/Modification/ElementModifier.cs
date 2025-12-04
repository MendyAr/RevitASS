using Autodesk.Revit.DB;
using System;

namespace Structor.Commands.Modification
{
    /// <summary>
    /// Handles element modification operations (parameter changes, move, rotate) in Revit
    /// </summary>
    public class ElementModifier
    {
        private readonly Document _doc;

        public ElementModifier(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Modify an element parameter
        /// </summary>
        public string ModifyElementParameter(string elementIdStr, string parameterName, string newValue)
        {
            try
            {
                if (!long.TryParse(elementIdStr, out long elementIdValue))
                    return $"Error: Invalid element ID '{elementIdStr}'";

                ElementId elementId = new ElementId(elementIdValue);
                Element element = _doc.GetElement(elementId);

                if (element == null)
                    return $"Error: Element with ID {elementIdStr} not found";

                using (Transaction trans = new Transaction(_doc, "Modify Parameter"))
                {
                    trans.Start();

                    // Find parameter by name
                    Parameter param = element.LookupParameter(parameterName);

                    if (param == null)
                        return $"Error: Parameter '{parameterName}' not found on element {elementIdStr}";

                    if (param.IsReadOnly)
                        return $"Error: Parameter '{parameterName}' is read-only";

                    // Set parameter value based on type
                    bool success = false;
                    switch (param.StorageType)
                    {
                        case StorageType.String:
                            success = param.Set(newValue);
                            break;

                        case StorageType.Integer:
                            if (int.TryParse(newValue, out int intValue))
                                success = param.Set(intValue);
                            break;

                        case StorageType.Double:
                            if (double.TryParse(newValue, out double doubleValue))
                            {
                                // Convert to feet if it's a length parameter
                                if (param.GetUnitTypeId()?.TypeId == "autodesk.spec.aec:length-2.0.0")
                                    doubleValue = doubleValue / 304.8; // mm to feet

                                success = param.Set(doubleValue);
                            }
                            break;

                        case StorageType.ElementId:
                            if (long.TryParse(newValue, out long idValue))
                                success = param.Set(new ElementId(idValue));
                            break;
                    }

                    if (!success)
                    {
                        trans.RollBack();
                        return $"Error: Failed to set parameter '{parameterName}' to value '{newValue}'";
                    }

                    trans.Commit();

                    return $"Parameter '{parameterName}' modified successfully\n" +
                           $"Element ID: {elementIdStr}\n" +
                           $"New value: {newValue}";
                }
            }
            catch (Exception ex)
            {
                return $"Error modifying parameter: {ex.Message}";
            }
        }

        /// <summary>
        /// Move an element in 3D space
        /// </summary>
        public string MoveElement(string elementIdStr, double deltaX, double deltaY, double deltaZ)
        {
            try
            {
                if (!long.TryParse(elementIdStr, out long elementIdValue))
                    return $"Error: Invalid element ID '{elementIdStr}'";

                ElementId elementId = new ElementId(elementIdValue);
                Element element = _doc.GetElement(elementId);

                if (element == null)
                    return $"Error: Element with ID {elementIdStr} not found";

                // Convert mm to feet
                double deltaXFeet = deltaX / 304.8;
                double deltaYFeet = deltaY / 304.8;
                double deltaZFeet = deltaZ / 304.8;

                XYZ translation = new XYZ(deltaXFeet, deltaYFeet, deltaZFeet);

                using (Transaction trans = new Transaction(_doc, "Move Element"))
                {
                    trans.Start();

                    ElementTransformUtils.MoveElement(_doc, elementId, translation);

                    trans.Commit();

                    string elementInfo = $"{element.Category?.Name ?? "Unknown"} (ID: {elementIdStr})";

                    return $"Element moved successfully: {elementInfo}\n" +
                           $"Delta X: {deltaX}mm\n" +
                           $"Delta Y: {deltaY}mm\n" +
                           $"Delta Z: {deltaZ}mm";
                }
            }
            catch (Exception ex)
            {
                return $"Error moving element: {ex.Message}";
            }
        }

        /// <summary>
        /// Rotate an element by a specified angle
        /// </summary>
        public string RotateElement(string elementIdStr, double angle)
        {
            try
            {
                if (!long.TryParse(elementIdStr, out long elementIdValue))
                    return $"Error: Invalid element ID '{elementIdStr}'";

                ElementId elementId = new ElementId(elementIdValue);
                Element element = _doc.GetElement(elementId);

                if (element == null)
                    return $"Error: Element with ID {elementIdStr} not found";

                // Get element location for rotation axis
                Location location = element.Location;
                XYZ rotationPoint;

                if (location is LocationPoint locationPoint)
                {
                    rotationPoint = locationPoint.Point;
                }
                else if (location is LocationCurve locationCurve)
                {
                    Curve curve = locationCurve.Curve;
                    rotationPoint = (curve.GetEndPoint(0) + curve.GetEndPoint(1)) / 2;
                }
                else
                {
                    // Use bounding box center
                    BoundingBoxXYZ bbox = element.get_BoundingBox(null);
                    if (bbox != null)
                    {
                        rotationPoint = (bbox.Min + bbox.Max) / 2;
                    }
                    else
                    {
                        return "Error: Cannot determine element location for rotation";
                    }
                }

                // Create rotation axis (vertical line through rotation point)
                Line rotationAxis = Line.CreateBound(rotationPoint, rotationPoint + XYZ.BasisZ);

                // Convert degrees to radians
                double angleRadians = angle * Math.PI / 180;

                using (Transaction trans = new Transaction(_doc, "Rotate Element"))
                {
                    trans.Start();

                    ElementTransformUtils.RotateElement(_doc, elementId, rotationAxis, angleRadians);

                    trans.Commit();

                    string elementInfo = $"{element.Category?.Name ?? "Unknown"} (ID: {elementIdStr})";
                    return $"Element rotated successfully\n" +
                           $"Element: {elementInfo}\n" +
                           $"Rotation: {angle} degrees (counter-clockwise)";
                }
            }
            catch (Exception ex)
            {
                return $"Error rotating element: {ex.Message}";
            }
        }
    }
}
