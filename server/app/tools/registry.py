"""
Function Registry - Central registry for all tool functions
Mirrors C# FunctionRegistry pattern for consistency
"""
from typing import Set, Dict, List, Optional
from dataclasses import dataclass
from enum import Enum


class FunctionType(Enum):
    """Type of function - query (read-only) or command (write)"""
    QUERY = "query"
    COMMAND = "command"


@dataclass
class FunctionMetadata:
    """Metadata about a registered function"""
    name: str
    type: FunctionType
    domain: str  # e.g., "elements", "walls", "floors", "spatial"
    category: str  # e.g., "finding", "listing", "analysis", "creation", "deletion"
    destructive: bool = False
    requires_dry_run: bool = False


class FunctionRegistry:
    """
    Central registry for all tool functions.
    Mirrors C# FunctionRegistry for consistency.

    Provides:
    - Function classification (query vs command)
    - Metadata lookup for each function
    - Lists of all functions by type
    """
    _query_functions: Set[str] = set()
    _command_functions: Set[str] = set()
    _metadata: Dict[str, FunctionMetadata] = {}
    _initialized: bool = False

    @classmethod
    def _ensure_initialized(cls) -> None:
        """Initialize registry with all functions on first access"""
        if cls._initialized:
            return
        cls._register_all_functions()
        cls._initialized = True

    @classmethod
    def _register_all_functions(cls) -> None:
        """Register all query and command functions"""
        # Element finding queries
        cls._register_query("findElementsBetweenGrids", "elements", "finding")
        cls._register_query("findElementsByCategory", "elements", "finding")
        cls._register_query("findElementsByLevel", "elements", "finding")
        cls._register_query("getElementDetails", "elements", "details")
        cls._register_query("findElementsByDimensions", "elements", "dimensions")

        # Listing queries
        cls._register_query("listAllGrids", "listing", "infrastructure")
        cls._register_query("listAllLevels", "listing", "infrastructure")
        cls._register_query("listAllWallTypes", "listing", "types")
        cls._register_query("listAllDoorTypes", "listing", "types")
        cls._register_query("listAllWindowTypes", "listing", "types")
        cls._register_query("listAllFloorTypes", "listing", "types")
        cls._register_query("listAllCeilingTypes", "listing", "types")
        cls._register_query("listAllBeamTypes", "listing", "types")
        cls._register_query("listAllColumnTypes", "listing", "types")

        # Wall queries
        cls._register_query("getWallsByType", "walls", "analysis")
        cls._register_query("getWallOpenings", "walls", "openings")
        cls._register_query("analyzeWallOpenings", "walls", "openings")
        cls._register_query("getOpeningsByType", "walls", "openings")
        cls._register_query("getWallsWithGeometry", "walls", "geometry")
        cls._register_query("getOpeningLocations", "walls", "openings")

        # Floor queries
        cls._register_query("getFloorsByLevel", "floors", "analysis")
        cls._register_query("analyzeFloorConnections", "floors", "connections")
        cls._register_query("analyzeSlopedFloors", "floors", "slopes")
        cls._register_query("analyzeFloorOpenings", "floors", "openings")
        cls._register_query("getFloorOpenings", "floors", "openings")
        cls._register_query("findMultiLoopFloors", "floors", "geometry")
        cls._register_query("findFloorElevationChanges", "floors", "elevation")

        # Beam queries
        cls._register_query("findSlopedBeams", "beams", "slopes")

        # Spatial queries
        cls._register_query("calculateElementVolume", "spatial", "volume")
        cls._register_query("findOverlappingElements", "spatial", "overlap")
        cls._register_query("measureDistanceBetweenElements", "spatial", "distance")
        cls._register_query("findMultiLevelElements", "spatial", "disconnection")
        cls._register_query("findDisconnectedElements", "spatial", "disconnection")
        cls._register_query("findHangingColumns", "spatial", "disconnection")

        # Context queries
        cls._register_query("getProjectStatistics", "context", "statistics")
        cls._register_query("getProjectContext", "context", "project")
        cls._register_query("getSelectedElementsContext", "context", "project")

        # Creation commands
        cls._register_command("createWall", "creation", "walls")
        cls._register_command("createDoor", "creation", "openings")
        cls._register_command("createWindow", "creation", "openings")
        cls._register_command("createFloor", "creation", "floors")
        cls._register_command("createCeiling", "creation", "floors")
        cls._register_command("createColumn", "creation", "structural")
        cls._register_command("createBeam", "creation", "structural")
        cls._register_command("createGrid", "creation", "infrastructure")
        cls._register_command("createLevel", "creation", "infrastructure")
        cls._register_command("createRoom", "creation", "rooms")

        # Modification commands
        cls._register_command("modifyElementParameter", "modification", "parameters")
        cls._register_command("moveElement", "modification", "transform")
        cls._register_command("rotateElement", "modification", "transform")
        cls._register_command("splitMultiLoopFloor", "modification", "transform", destructive=True)
        cls._register_command("copyElement", "modification", "copy")
        cls._register_command("copyElementToLevel", "modification", "copy")
        cls._register_command("resetWallProfile", "modification", "profile")

        # Sheet creation
        cls._register_command("createSheet", "creation", "sheets")

        # Deletion commands (destructive, require dry run)
        cls._register_command("deleteElement", "deletion", "single", destructive=True)
        cls._register_command("deleteElementsByFilter", "deletion", "bulk",
                            destructive=True, requires_dry_run=True)
        cls._register_command("deleteElementsBetweenGrids", "deletion", "bulk",
                            destructive=True, requires_dry_run=True)
        cls._register_command("deleteWallOpenings", "deletion", "openings", destructive=True)

        # View visibility commands (category-level)
        cls._register_command("hideCategories", "view", "visibility")
        cls._register_command("showCategories", "view", "visibility")
        cls._register_command("isolateCategories", "view", "visibility")
        cls._register_command("resetView", "view", "visibility")

        # View visibility commands (element-level)
        cls._register_command("isolateElements", "view", "visibility")
        cls._register_command("hideElements", "view", "visibility")
        cls._register_command("showElements", "view", "visibility")
        cls._register_command("selectElements", "view", "selection")

        # View query functions
        cls._register_query("listViews", "view", "listing")
        cls._register_query("listViewTemplates", "view", "listing")
        cls._register_query("getActiveView", "view", "details")
        cls._register_query("getViewProperties", "view", "details")

        # View creation commands
        cls._register_command("createFloorPlan", "view", "creation")
        cls._register_command("createCeilingPlan", "view", "creation")
        cls._register_command("createSection", "view", "creation")
        cls._register_command("createElevation", "view", "creation")
        cls._register_command("create3DView", "view", "creation")
        cls._register_command("createCallout", "view", "creation")
        cls._register_command("duplicateView", "view", "creation")

        # View management commands
        cls._register_command("switchToView", "view", "management")
        cls._register_command("renameView", "view", "management")
        cls._register_command("deleteView", "view", "management", destructive=True)
        cls._register_command("applyViewTemplate", "view", "management")
        cls._register_command("setViewScale", "view", "management")
        cls._register_command("setViewDetailLevel", "view", "management")

        # View graphics commands (V/G overrides)
        cls._register_command("setCategoryOverrides", "view", "graphics")
        cls._register_command("setElementOverrides", "view", "graphics")

    @classmethod
    def _register_query(cls, name: str, domain: str, category: str) -> None:
        """Register a query function"""
        cls._query_functions.add(name)
        cls._metadata[name] = FunctionMetadata(
            name=name,
            type=FunctionType.QUERY,
            domain=domain,
            category=category
        )

    @classmethod
    def _register_command(cls, name: str, domain: str, category: str,
                         destructive: bool = False, requires_dry_run: bool = False) -> None:
        """Register a command function"""
        cls._command_functions.add(name)
        cls._metadata[name] = FunctionMetadata(
            name=name,
            type=FunctionType.COMMAND,
            domain=domain,
            category=category,
            destructive=destructive,
            requires_dry_run=requires_dry_run
        )

    @classmethod
    def is_query_function(cls, name: str) -> bool:
        """Check if a function is a query (read-only) function"""
        cls._ensure_initialized()
        return name in cls._query_functions

    @classmethod
    def is_command_function(cls, name: str) -> bool:
        """Check if a function is a command (write) function"""
        cls._ensure_initialized()
        return name in cls._command_functions

    @classmethod
    def is_destructive(cls, name: str) -> bool:
        """Check if a function is destructive (deletes data)"""
        cls._ensure_initialized()
        meta = cls._metadata.get(name)
        return meta.destructive if meta else False

    @classmethod
    def requires_dry_run(cls, name: str) -> bool:
        """Check if a function should use dryRun=true first"""
        cls._ensure_initialized()
        meta = cls._metadata.get(name)
        return meta.requires_dry_run if meta else False

    @classmethod
    def get_metadata(cls, name: str) -> Optional[FunctionMetadata]:
        """Get metadata for a function"""
        cls._ensure_initialized()
        return cls._metadata.get(name)

    @classmethod
    def get_all_query_names(cls) -> List[str]:
        """Get all registered query function names"""
        cls._ensure_initialized()
        return sorted(list(cls._query_functions))

    @classmethod
    def get_all_command_names(cls) -> List[str]:
        """Get all registered command function names"""
        cls._ensure_initialized()
        return sorted(list(cls._command_functions))

    @classmethod
    def get_functions_by_domain(cls, domain: str) -> List[str]:
        """Get all function names in a specific domain"""
        cls._ensure_initialized()
        return [name for name, meta in cls._metadata.items() if meta.domain == domain]

    @classmethod
    def get_destructive_functions(cls) -> List[str]:
        """Get all destructive function names"""
        cls._ensure_initialized()
        return [name for name, meta in cls._metadata.items() if meta.destructive]
