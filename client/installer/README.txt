================================================================================
                    STRUCTOR AI ASSISTANT FOR REVIT 2026
                           Installation Instructions
================================================================================

REQUIREMENTS
------------
- Autodesk Revit 2026 (must be installed first)
- Windows 10/11
- Internet connection (to reach cloud server)

INSTALLATION
------------
1. Make sure Revit 2026 is CLOSED

2. Double-click "INSTALL.bat"

3. Open Revit 2026 -> Add-Ins tab -> Click "Chat Panel" under Structor

4. Create an account or login with your email/password

That's it! Everything is pre-configured.

UPDATE
------
To update to a new version, simply run INSTALL.bat again.
Your settings and login are preserved.

UNINSTALLATION
--------------
1. Close Revit 2026

2. Double-click "UNINSTALL.bat"

3. Follow the prompts

FILES INSTALLED
---------------
  %APPDATA%\Autodesk\Revit\Addins\2026\
      Structor.addin             - Add-in manifest (Revit scans here)
      Structor\
          Structor.dll           - Main application

  %APPDATA%\Structor\
      settings.json              - User settings & auth tokens

TROUBLESHOOTING
---------------
Problem: "Chat Panel" button doesn't appear in Revit
Solution:
  - Check that Structor.addin exists at:
    %APPDATA%\Autodesk\Revit\Addins\2026\Structor.addin
  - Make sure it is NOT inside the Structor subfolder
  - Restart Revit completely

Problem: "Failed to connect to server"
Solution:
  - Check your internet connection
  - The server may be temporarily down — try again in a few minutes

Problem: "Authentication failed"
Solution:
  - Try logging out and logging back in
  - Create a new account if you don't have one
  - Contact support if the problem persists

SUPPORT
-------
Contact: Mendy
================================================================================
