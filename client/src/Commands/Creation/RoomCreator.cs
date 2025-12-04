using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Structor.Core.Abstractions;
using System;

namespace Structor.Commands.Creation
{
    /// <summary>
    /// Handles room creation operations in Revit
    /// </summary>
    public class RoomCreator
    {
        private readonly Document _doc;
        private readonly IElementCache _cache;

        public RoomCreator(Document doc, IElementCache cache)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        /// <summary>
        /// Create a room at a specific location
        /// </summary>
        public string CreateRoom(string levelName, double x, double y, string roomName = null, string roomNumber = null)
        {
            try
            {
                // Find level from cache
                Level level = _cache.FindLevel(levelName);

                if (level == null)
                    return $"Error: Level '{levelName}' not found";

                // Convert mm to feet
                XYZ point = new XYZ(x / 304.8, y / 304.8, level.Elevation);

                using (Transaction trans = new Transaction(_doc, "Create Room"))
                {
                    trans.Start();

                    // Create room
                    Room room = _doc.Create.NewRoom(level, new UV(point.X, point.Y));

                    // Set room name if provided
                    if (!string.IsNullOrEmpty(roomName))
                    {
                        room.Name = roomName;
                    }

                    // Set room number if provided
                    if (!string.IsNullOrEmpty(roomNumber))
                    {
                        room.Number = roomNumber;
                    }

                    trans.Commit();

                    return $"Room created successfully\n" +
                           $"Room ID: {room.Id.Value}\n" +
                           $"Name: {room.Name}\n" +
                           $"Number: {room.Number}\n" +
                           $"Level: {levelName}\n" +
                           $"Location: ({x}, {y}) mm";
                }
            }
            catch (Exception ex)
            {
                return $"Error creating room: {ex.Message}";
            }
        }
    }
}
