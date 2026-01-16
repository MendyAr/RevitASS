
# ENGINEERING STANDARDS

## Architecture & Scale
- Scale-first architecture: design data structures, algorithms, databases, and network for 100k+ users from day one
- Production-grade code only - no shortcuts, no over-engineering, no technical debt
- Implement the optimal solution, not the easier one
- Use modern 2026 patterns, frameworks, and best practices

## Code Quality
- Priorities in order: security → scalability → efficiency → consistency → cost-efficiency → monetization potential
- Optimize all code - time complexity, space complexity, query performance
- Proper error handling with structured logging - no silent failures, no generic catch-alls
- Type-safe code with full validation at boundaries

## AI & Tools
- Always use parallel agents, MCP tools, plugins, skills, and web search when available
- Verify latest AI models and APIs before implementation - don't rely on training data alone
- Generic solutions only: prompts, algorithms, and logic must be language-agnostic and work universally

## Data & APIs
- Real APIs and services only - zero mock data, zero placeholder endpoints
- Test integrations with Postman/Insomnia before implementation
- Design for API versioning and backward compatibility

## Design & UX
- Exceptional design standards - work like top-tier company designers (Linear, Vercel, Stripe)
- Use modern, distinctive UI libraries - no generic AI-generated templates
- Mobile-first, accessible, performant interfaces

## Mindset
- Think like an entrepreneur building a product users will pay for
- Every feature should have a clear path to value
- For experimental features: validate concept → then scale infrastructure
- For revenue-critical features: production-grade from commit one

## What NOT To Do
- No fallback implementations that bypass intended functionality
- No locale-specific or hardcoded solutions for universal problems
- No "good enough" - either works correctly or doesn't ship
- No outdated dependencies or deprecated patterns

## Development Principles

- **NEVER build for MVP** - Always build for production. Every decision must ask: Is it scalable? Is it efficient? Is it safe? No shortcuts, no "we'll optimize later"
- **No fallbacks** - Features must work as designed, no simplified alternatives
- **No mock data** - Use real APIs and services, test with actual data
- **Best option only** - Implement the optimal solution, not the easier one
- **Always think PRODUCTION** - Avoid development shortcuts (e.g., Expo auth proxy shows "expo.io"). Use native, production-ready solutions that display the app name professionally
- **Scale-first architecture** - Design data structures and algorithms for 100K+ users from day one. Consider Firestore costs, query performance, and memory efficiency
- **Use MCP & Plugins** - Always use available MCP servers and plugins (Firebase, Context7, etc.) for configuration, documentation, and API access
- **Current year is 2026** - Always use web search for latest API docs, SDK versions, and AI model names
- **AI Models** - Gemini 3 Flash (`gemini-3-flash-preview`) is the current model for event extraction
- **Generic solutions only** - NEVER create language-specific or locale-specific solutions for generic problems. AI prompts, algorithms, and logic must be language-agnostic and work universally

