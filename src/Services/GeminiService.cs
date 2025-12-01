using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace RevitGeminiChat
{
    public static class GeminiService
    {
        private static readonly string ApiKey = "AIzaSyAHEYzqnkuwMQxfAP_AGGuFEppDKCXGCgA";
        private static readonly string Model = "gemini-3-pro-preview";
        private static readonly string Endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Model}:generateContent?key={ApiKey}";

        /// <summary>
        /// Function declarations for Revit queries
        /// </summary>
        private static readonly object[] FunctionDeclarations = new object[]
        {
            new
            {
                name = "findElementsBetweenGrids",
                description = "Searches for elements located between two grid lines in the Revit project. Use this when the user asks about elements between specific grids (e.g., 'between E2 and E3', 'wall between grid A and B')",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        gridName1 = new
                        {
                            type = "string",
                            description = "First grid name (e.g., 'E2', 'A', '1')"
                        },
                        gridName2 = new
                        {
                            type = "string",
                            description = "Second grid name (e.g., 'E3', 'B', '2')"
                        },
                        levelName = new
                        {
                            type = "string",
                            description = "Optional level name to filter results (e.g., 'Level 1', 'L1')"
                        },
                        categoryName = new
                        {
                            type = "string",
                            description = "Optional category name to filter (e.g., 'Walls', 'Structural Framing', 'Doors')"
                        }
                    },
                    required = new[] { "gridName1", "gridName2" }
                }
            },
            new
            {
                name = "findElementsByCategory",
                description = "Finds all elements of a specific category in the project. Use this when user asks about all elements of a type (e.g., 'all walls', 'show me doors', 'list columns')",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        categoryName = new
                        {
                            type = "string",
                            description = "Category name (e.g., 'Walls', 'Doors', 'Windows', 'Structural Columns', 'Floors')"
                        },
                        levelName = new
                        {
                            type = "string",
                            description = "Optional level name to filter (e.g., 'Level 1', 'L1')"
                        },
                        limit = new
                        {
                            type = "integer",
                            description = "Maximum number of results to return (default 50)"
                        }
                    },
                    required = new[] { "categoryName" }
                }
            },
            new
            {
                name = "findElementsByLevel",
                description = "Finds all elements on a specific level. Use when user asks about a specific level (e.g., 'what's on level 1?', 'show elements at L2')",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        levelName = new
                        {
                            type = "string",
                            description = "Level name (e.g., 'Level 1', 'L1', 'Ground Floor')"
                        },
                        categoryName = new
                        {
                            type = "string",
                            description = "Optional category to filter by"
                        },
                        limit = new
                        {
                            type = "integer",
                            description = "Maximum number of results (default 50)"
                        }
                    },
                    required = new[] { "levelName" }
                }
            },
            new
            {
                name = "getElementDetails",
                description = "Gets detailed information about a specific element by its ID. Use when you need detailed info about a specific element",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        elementId = new
                        {
                            type = "string",
                            description = "Element ID as string"
                        }
                    },
                    required = new[] { "elementId" }
                }
            },
            new
            {
                name = "listAllGrids",
                description = "Lists all grid lines available in the project. Use when user asks what grids exist or wants to see all grids",
                parameters = new
                {
                    type = "object",
                    properties = new { }
                }
            },
            new
            {
                name = "getWallOpenings",
                description = "Gets all openings (doors and windows) in a specific wall. Use when user asks about openings, doors, or windows in a specific wall (e.g., 'show openings in wall 12345', 'what doors are in this wall?', 'פתחים בקיר')",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        wallId = new
                        {
                            type = "string",
                            description = "Wall element ID as string"
                        },
                        includeDetails = new
                        {
                            type = "boolean",
                            description = "Include detailed information about each opening (default true)"
                        }
                    },
                    required = new[] { "wallId" }
                }
            },
            new
            {
                name = "analyzeWallOpenings",
                description = "Analyzes openings in all walls or walls on a specific level. Shows which walls have openings and which don't. Use when user asks to analyze openings across multiple walls (e.g., 'analyze wall openings', 'which walls have doors?', 'show me walls without windows', 'נתח פתחים בקירות')",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        levelName = new
                        {
                            type = "string",
                            description = "Optional level name to filter (e.g., 'Level 1', 'L01')"
                        },
                        wallFunction = new
                        {
                            type = "string",
                            description = "Optional wall function filter: 'architectural' or 'structural'"
                        },
                        includeDetails = new
                        {
                            type = "boolean",
                            description = "Include detailed information (default true)"
                        }
                    },
                    required = new string[] { }
                }
            },
            new
            {
                name = "getOpeningsByType",
                description = "Gets all openings of a specific type (doors or windows) in the project. Use when user asks about all doors or all windows (e.g., 'show all doors', 'list windows', 'כל הדלתות', 'חלונות בפרויקט')",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        openingType = new
                        {
                            type = "string",
                            description = "Type of opening: 'door' or 'window' (supports Hebrew: 'דלת' or 'חלון')"
                        },
                        levelName = new
                        {
                            type = "string",
                            description = "Optional level name to filter"
                        },
                        includeDetails = new
                        {
                            type = "boolean",
                            description = "Include detailed information (default true)"
                        },
                        limit = new
                        {
                            type = "integer",
                            description = "Maximum number of results (default 50)"
                        }
                    },
                    required = new[] { "openingType" }
                }
            }
        };

        /// <summary>
        /// Sends a message with full conversation history and function calling support
        /// </summary>
        public static async Task<GeminiResponse> SendMessageWithHistoryAsync(
            string systemPrompt,
            List<ConversationMessage> conversationHistory)
        {
            using (var client = new HttpClient())
            {
                // Build contents array with system instructions and conversation history
                var contentsList = new List<object>();

                // Add system prompt as first user message
                if (!string.IsNullOrEmpty(systemPrompt))
                {
                    contentsList.Add(new
                    {
                        role = "user",
                        parts = new[] { new { text = systemPrompt } }
                    });

                    // Add a model acknowledgment
                    contentsList.Add(new
                    {
                        role = "model",
                        parts = new[] { new { text = "Understood. I will assist you with the Revit project based on the context provided." } }
                    });
                }

                // Add conversation history
                foreach (var msg in conversationHistory)
                {
                    contentsList.Add(new
                    {
                        role = msg.Role,
                        parts = msg.Parts
                    });
                }

                var requestBody = new
                {
                    contents = contentsList.ToArray(),
                    tools = new[]
                    {
                        new
                        {
                            functionDeclarations = FunctionDeclarations
                        }
                    },
                    generationConfig = new
                    {
                        temperature = 0.7,
                        topK = 40,
                        topP = 0.95,
                        maxOutputTokens = 8192
                    }
                };

                string jsonPayload = JsonConvert.SerializeObject(requestBody, Formatting.Indented);
                var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

                try
                {
                    var response = await client.PostAsync(Endpoint, content);
                    string resultJson = await response.Content.ReadAsStringAsync();

                    if (response.IsSuccessStatusCode)
                    {
                        JObject json = JObject.Parse(resultJson);
                        var candidate = json["candidates"]?[0];
                        var contentPart = candidate?["content"];
                        var parts = contentPart?["parts"] as JArray;

                        if (parts != null && parts.Count > 0)
                        {
                            var firstPart = parts[0];

                            // Check if it's a function call
                            if (firstPart["functionCall"] != null)
                            {
                                var functionCall = firstPart["functionCall"];
                                return new GeminiResponse
                                {
                                    Type = ResponseType.FunctionCall,
                                    FunctionName = functionCall["name"]?.ToString(),
                                    FunctionArguments = functionCall["args"]?.ToString()
                                };
                            }
                            // Regular text response
                            else if (firstPart["text"] != null)
                            {
                                return new GeminiResponse
                                {
                                    Type = ResponseType.Text,
                                    Text = firstPart["text"].ToString()
                                };
                            }
                        }

                        return new GeminiResponse
                        {
                            Type = ResponseType.Error,
                            Text = $"Unexpected response format:\n{resultJson}"
                        };
                    }
                    else
                    {
                        return new GeminiResponse
                        {
                            Type = ResponseType.Error,
                            Text = $"API Error: {response.StatusCode}\n{resultJson}"
                        };
                    }
                }
                catch (System.Exception ex)
                {
                    return new GeminiResponse
                    {
                        Type = ResponseType.Error,
                        Text = $"Exception: {ex.Message}\nStack: {ex.StackTrace}"
                    };
                }
            }
        }
    }

    public enum ResponseType
    {
        Text,
        FunctionCall,
        Error
    }

    public class GeminiResponse
    {
        public ResponseType Type { get; set; }
        public string Text { get; set; }
        public string FunctionName { get; set; }
        public string FunctionArguments { get; set; }
    }

    /// <summary>
    /// Represents a message in the conversation
    /// </summary>
    public class ConversationMessage
    {
        public string Role { get; set; }  // "user" or "model"
        public object[] Parts { get; set; }

        // Convenience constructor for text-only messages
        public ConversationMessage(string role, string text)
        {
            Role = role;
            Parts = new object[] { new { text = text } };
        }

        // Constructor for function call responses
        public ConversationMessage(string role, object[] parts)
        {
            Role = role;
            Parts = parts;
        }

        // Helper to create function response message
        public static ConversationMessage CreateFunctionResponse(string functionName, string response)
        {
            return new ConversationMessage("function", new object[]
            {
                new
                {
                    functionResponse = new
                    {
                        name = functionName,
                        response = new
                        {
                            result = response
                        }
                    }
                }
            });
        }
    }
}
