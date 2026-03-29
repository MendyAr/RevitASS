# Structor — AI Assistant for Revit 2026 🤖

AI-powered assistant for Autodesk Revit 2026 using Google Gemini.

---

## Architecture

```
User (Revit Plugin)
  ↓ HTTP (Polling)
FastAPI Backend (Google Cloud Run)
  ↓ Tool Selection (Pinecone Vector Search)
  ↓ Gemini LLM (Function Calling)
  ↓ Tool Proxy
Revit Execution Layer (Revit API)
```

## Key Features

- **Agentic Workflow**: Multi-step task execution using ADK.
- **60+ Revit Tools**: support for Queries (35+) and Commands (25+).
- **Secure Auth**: Firebase Authentication with encrypted token storage.
- **Clean Deployment**: 1-click installation for clients via PowerShell.
- **Global Deployment**: Fast response times via Google Cloud Run (US and Israel regions).

---

## Project Structure

```
RevitAss/
├── client/                 # C# Revit Plugin (.NET 8)
│   ├── src/                # Source code (WPF UI, Revit integration)
│   ├── installer/          # 1-click installer scripts
│   ├── Build-Package.ps1   # Production build script
│   └── Structor.csproj     # Project file
├── server/                 # Python FastAPI Backend
│   ├── app/                # Application logic (Agents, Tools, API)
│   ├── Dockerfile          # Cloud Run container definition
│   ├── requirements.txt    # Python dependencies
│   └── .env                # Local secrets
├── dataconnect/             # Firebase Data Connect (PostgreSQL)
└── README.md                # This file
```

---

## Local Development Setup

### 1. Server Setup (Python)
```bash
cd server
pip install -r requirements.txt
# Configure your .env file with GEMINI_API_KEY and PINECONE_API_KEY
uvicorn app.main:app --host 0.0.0.0 --port 8000
```

### 2. Client Setup (.NET 8)
```powershell
cd client
# Build and package for testing
.\Build-Package.ps1
```

---

## Production Deployment

### 1. Server (Google Cloud Run)
The server is deployed to **Google Cloud Run**.
```bash
cd server
gcloud run deploy structor-server --source . --region me-west1
```
*(Use `me-west1` for Israel or `us-central1` for USA)*

### 2. Client (Revit Add-in)
Build the production package:
```powershell
cd client
.\Build-Package.ps1
```
This produces `Structor-vX.Y.Z.zip`. Send this to clients. They only need to run **`INSTALL.bat`**.

---

## Documentation Links

- [Client Documentation (Detailed Interface & Tools)](client.md)
- [Server Documentation (Architecture, API & Deployment)](server.md)

---

- **Revit Version**: Requires Revit 2026 (.NET 8)

## Contact

For issues or questions, contact the development team.
---

**Built with ❤️ for Revit Engineers**