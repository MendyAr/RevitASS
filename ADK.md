Agent Development Kit (ADK) – Overview and
Comprehensive Guide
Introduction
The Agent Development Kit (ADK) is a flexible, modular framework from Google for building, testing, and
deploying AI agents. It was designed to make agent development feel more like standard software
development, providing structure and tools to create complex agent-based applications . ADK is
model-agnostic and deployment-agnostic – while optimized for Google’s Gemini models and ecosystem, it
can integrate with various Large Language Models (LLMs) and run in different environments . It
supports multiple programming languages (Python, TypeScript, Go, and Java) with similar capabilities
across each, allowing developers to use ADK in the language they are most comfortable with. The goal of
ADK is to simplify the creation of intelligent agents that can handle anything from simple tasks to complex,
multi-step workflows by providing a robust set of primitives and services out-of-the-box .
Design Philosophy: ADK promotes a software engineering approach to AI agents. Agents, tools, and
workflows are defined explicitly (via code or config), enabling predictable behavior and easier debugging. At
the same time, ADK embraces the flexibility of LLM-driven reasoning where appropriate. Key design
principles include modularity, reusability, and interoperability – you can compose multiple agents into
larger systems, equip agents with a variety of tools, and integrate third-party services easily . In
essence, ADK aims to provide all the building blocks needed to build, manage, evaluate, and deploy
agents in a systematic way .
1 2
1
3
4 5
3
1
Architecture and Core Components
Figure: High-level architecture of ADK, illustrating its major components and capabilities (agents, tools,
orchestration, memory, artifacts, streaming, etc.) and how they come together in agent development.
At a high level, ADK’s architecture revolves around a few core components that work together to support
agent development. These components abstract common patterns (like tool usage or memory
management) and handle heavy lifting (like event handling and context management) so you can focus on
your agent’s logic. The major elements include:
Agent: The fundamental unit of work – an agent is a self-contained autonomous entity designed to
achieve specific goals or tasks . All agents inherit from a base class ( BaseAgent ) that provides
common functionality. There are different types of agents for different purposes (described below),
but every agent can interact with users, perform actions, and produce outputs. Agents can use LLMs
to drive their behavior (in which case they are LLM Agents) or follow deterministic logic (Workflow
Agents) . An agent may also encapsulate custom logic or integrate external processes (Custom
Agents). Essentially, an agent is the “brain” or controller in the ADK framework that decides what to
do next in pursuit of its goal .
Tool: Tools extend an agent’s capabilities beyond basic conversation or text generation . A tool is
typically a function or API an agent can call to perform some action in the external world or fetch
information. Examples include searching the web, executing code, querying a database, calling an
external API, or even invoking another agent as a sub-routine. By using tools, agents can observe
and act on the world around them rather than being limited to just producing text. ADK comes with
a rich ecosystem of pre-built tools (for web search, code execution, Google Cloud services, thirdparty APIs, etc.), and also allows developers to define custom tools easily . Tools are crucial
for enabling agents to perform complex tasks – for example, an agent might call a calculate()
tool to run a math computation or use a GoogleSearch tool to retrieve real-time information.
•
6
6
7
• 8
9 10
2
Tools can even include other agents (via an AgentTool), meaning an agent can delegate a sub-task
to a different agent as if it were just another tool .
Runner and Event Loop: The ADK runtime includes a Runner component that orchestrates the
execution of agents and tools through an event-driven loop . The event loop is the heartbeat of
an ADK agent’s execution: it processes a sequence of Events that represent everything that happens
in a session (user inputs, agent outputs, tool invocations, etc.) . The Runner feeds events to the
agent and handles responses. For example, when a user message event comes in, the Runner
invokes the agent; the agent (if it’s an LLM agent) may decide to call a tool, which generates a toolinvocation event; the tool’s result comes back as another event, and so on, until the agent produces
a final answer. This loop, which can support streaming outputs and concurrent actions, ensures
orderly execution and proper logging of each step. In short, the Runner + event loop is the
execution engine that carries out the agent’s logic step by step , coordinating between the
agent’s reasoning process and any external tool calls or services.
Event: In ADK, every significant action or communication is captured as an Event object. Events
form the chronological history of a conversation or agent session . There are events for user
messages, agent responses, tool requests, tool results, errors, etc. Each Event can include data such
as the author (user or agent name), the content or action taken, timestamps, and any metadata.
Events are recorded by the session and can be inspected for debugging or used in evaluation. They
allow ADK to provide a trace of agent behavior step-by-step, which is invaluable for understanding
what the agent did and why. The event log is accessible via the Developer UI and can also be used
for replaying or “rewinding” sessions if needed.
Session and State: ADK manages conversational context through a Session object that tracks the
ongoing interaction. A session holds the sequence of events (conversation history) and the agent’s
State, which is the short-term memory or working memory for that session . The State is
essentially a dictionary of variables or data that the agent can persist across turns within the same
conversation – for example, intermediate results, assumptions, or any key-value data the agent
wants to remember during the conversation. State can be used by the agent’s prompts (for instance,
injecting prior answers or user-provided information into the LLM prompt on subsequent turns).
ADK ensures that state updates happen at appropriate times in the event loop (so the agent doesn’t
read its own not-yet-committed updates mid-step, avoiding inconsistencies). Each session is isolated:
if a new user or new conversation starts, it will have a fresh session (and fresh state) unless longterm memory is used.
Memory: Distinct from the per-session state, ADK also provides a concept of Memory for longerterm persistence . Memory in ADK typically refers to storing information that persists across
multiple sessions with the same user (or agent). For example, an agent could remember a user’s
preferences or past conversations using a Memory service. Out of the box, ADK’s architecture
supports plugging in memory modules (e.g., vector stores or databases) via its Memory interface,
allowing agents to recall facts from previous interactions even after a session ends. In summary,
State = short-term memory within one session, while Memory = long-term memory across sessions.
The framework’s SessionService and related components handle these concerns, so developers can
enable persistent memory if their agent needs it .
9
•
11
11
11
•
12
•
13
•
14 15
16 17
3
Context Management: Because LLMs have context length limits, ADK includes features for context
caching and compression to manage what information is sent to the model. Context caching
means reusing a cached representation of long-standing context so that it doesn’t need to be
regenerated or resent on every turn . Context compression refers to techniques to summarize
or compress older events when the conversation history grows too large . ADK provides utilities
for these (for example, developers can enable automatic compression of earlier messages or store
certain context as an “artifact” rather than raw text). These features help keep prompts within token
limits and reduce cost, while preserving important information.
Artifact: An Artifact in ADK is a mechanism for handling binary or larger data that may be produced
or used by agents . For instance, an agent might generate an image, retrieve a PDF, or produce a
CSV file as part of its operation – such data can be stored as an Artifact. Artifacts are named,
versioned pieces of data associated with a session (or sometimes with a user) . The ADK’s artifact
management allows agents to save these files and load them later, and even pass artifact references
between agents. This is critical for multimodal interactions (like an agent creating an image and then
describing it) or for long workflows where intermediate data needs to be saved. The framework
provides an ArtifactService that handles storing and retrieving these artifacts (potentially in
cloud storage if configured) . For example, if an agent uses a tool that generates a chart image, it
can save it as an artifact and later retrieve it to send to the user or to analyze further.
Callback: Callbacks allow developers to inject custom logic at specific points in the agent’s
execution cycle . ADK defines various hook points (for example: before an agent thinks, after a
tool is executed, when an error occurs, etc.) where you can register callback functions. This is useful
for implementing things like logging, filtering content, modifying the agent’s behavior dynamically,
or integrating with external monitoring systems. There are different types of callbacks (pre-tool,
post-tool, pre-agent response, etc.) and ADK supports patterns like Callback Chains (multiple
callbacks) and conditional callbacks . For instance, you might use a callback to scan the agent’s
draft answer for disallowed content and block or adjust it before it’s sent out. Or use a callback to
capture metrics about tool usage. In summary, callbacks provide a flexible extension mechanism to
customize the agent’s runtime behavior without altering its core logic.
Models: ADK is LLM-agnostic in that it defines a BaseLlm interface to communicate with
underlying language models . The Model backing an LLM Agent can be Gemini (Google’s model)
or other providers like Anthropic’s Claude, OpenAI, open-source models, etc., as long as there’s an
integration. ADK provides built-in support or guides for multiple models (Gemini, Claude, Vertex AI
models, Apigee AI Gateway for corporate APIs, Ollama for local models, vLLM, LiteLLM, etc.) .
Selecting a model is typically as simple as specifying a model name or configuration when creating
an LLM agent (for example, model="gemini-2.5-flash" for a particular Gemini model variant
). ADK’s architecture handles the differences in API calls or authentication for these models
behind the scenes, so from the agent’s perspective, it just sends prompts and receives completions.
This abstraction allows developers to experiment with different LLMs or switch models in the future
with minimal changes. (Do note that to use certain models like Gemini, you will need appropriate API
keys or credentials, which ADK can read from environment variables or config.)
Planning: ADK supports an advanced capability called Planning, wherein an LLM-driven agent can
break down complex tasks into sub-tasks or steps (similar to the ReAct paradigm) . The
framework includes an optional Planner component for LLM Agents that, when enabled, helps the
•
18
18
•
19
19
20
•
21
21
•
22
23
24
•
25
4
agent generate and follow a plan for multi-step problems . This means the agent can internally
reason something like, “First I should do X, then Y, then Z,” and ADK can execute those planned steps
one by one (potentially using tools or sub-agents for each step). Planning is particularly useful for
complex workflows and can be configured via the agent settings (e.g., enabling a planner in the
agent’s config). If an agent has planning enabled, the LLM’s output can include a structured plan that
ADK will interpret to dispatch actions in sequence. This is an example of how ADK blends dynamic
LLM reasoning with structured execution control.
In addition to these core components, ADK’s ecosystem encompasses features like multimodal streaming,
evaluation utilities, debugging and trace visualization, and more . We will cover many of these
aspects in sections below. The key takeaway is that ADK provides a comprehensive architecture: from agent
definitions and hierarchical composition, to tool integration, to runtime event handling, to memory and
data management – it’s all built-in and designed to work together.
Agent Types and Structure
In ADK, every agent is a subclass of BaseAgent , but there are three primary agent paradigms provided
for different use cases :
LLM Agents – powered by a Large Language Model for reasoning
Workflow Agents – deterministic controllers of other agents (no LLM needed for control logic)
Custom Agents – developer-defined agents with bespoke logic (extending BaseAgent directly)
Each agent type has a particular role and structure, and they can also be combined hierarchically into multiagent systems. Choosing the right agent type (or combination) is important for designing your solution .
Below we discuss each type:
LLM Agents (Language-Model-driven Agents)
LLM Agents (represented by the LlmAgent class, often just called Agent ) are agents that use an
underlying large language model as their “thinking engine” . These agents are capable of understanding
natural language, performing reasoning, making decisions, and generating responses flexibly because they
rely on the LLM’s capabilities. LLM Agents are what you use for open-ended or knowledge-intensive tasks –
for example, a customer support bot, a coding assistant, or any agent that needs to interpret user input
and figure out the next steps on the fly.
Key characteristics of LLM Agents:
Non-deterministic, AI-driven behavior: Unlike hard-coded logic, an LLM agent’s choices (e.g. what
to say, whether to use a tool, which tool to use, whether to delegate to another agent) come from
the language model’s outputs given the current context and instructions . This means they can
handle dynamic and unpredictable scenarios, but it also means their behavior isn’t fixed – repeated
runs might vary slightly, and they require good prompt instructions to behave as desired.
Configuration: To define an LLM Agent, you typically specify:
26
27
28 29
1.
2.
3.
30
31
•
32
•
5
A name – unique identifier for the agent (especially important in multi-agent setups so agents can
refer to each other) .
An optional description – a short summary of the agent’s role or capabilities. This description is
primarily used in multi-agent contexts, where one agent might decide to hand off a query to
another; the LLM will consider agent descriptions to pick the right helper .
The model – which LLM to use (by name or config). For example, "gemini-2.5-flash" or
"claude-2" or an OpenAI model name . ADK has a Models section listing supported model
identifiers and any setup needed .
An instruction – this is essentially the system or prompt directive that guides the agent’s behavior
. The instruction (sometimes called “system prompt” or persona) tells the agent who it is, what its
goal is, how it should behave, and how to use its tools. It’s arguably the most important piece for
shaping an LLM agent’s performance . For example, an instruction might say “You are an agent
that provides the capital city of a country. Use the get_capital_city tool to find answers and
respond clearly with the capital city.” This way the agent knows its exact task and how to accomplish it.
Instructions can include step-by-step guidelines, persona style, constraints (like “don’t answer
anything unrelated”), and even few-shot examples . ADK allows the instruction to be a static
string or a dynamic template (you can include placeholders that get filled with values from the state
or artifacts at runtime) .
A set of tools – the tools this agent is allowed to use in its reasoning process . If you don’t give an
LLM agent any tools, it’s effectively just a plain LLM chatbot constrained by its prompt. But with tools,
the agent can take actions. You provide a list of tool functions or tool objects; each tool ideally has a
name and description that the LLM will see. In the instruction prompt, you should also tell the agent
when/how to use each tool . Common tools might include things like search() or
calculate() or custom domain-specific tools. ADK’s integration makes calling a tool as simple as
the LLM outputting an action like <ToolName>(parameters) which the event loop will catch and
execute, returning the result to the agent.
Advanced settings: LLM Agents can also be configured with optional parameters such as input/
output schemas (to structure the agent’s I/O), a planner flag to enable multi-step planning (if you
want the agent to internally generate a plan) , a code execution mode toggle (to allow or disallow
the agent from executing code if a code tool is present) , and parameters for the generation (like
temperature, max tokens via a generate_content_config ) . These give fine-grained control
over the agent’s operation.
The execution loop of an LLM Agent involves using the model to decide next steps. When an LLM agent is
invoked (say, when a new user question event arrives), the ADK runtime will assemble a prompt that
includes the agent’s instruction, the conversation history (events), and maybe additional context (state,
artifacts) as specified. The model generates an output that could be a direct answer or an action (like a tool
invocation or a special directive). ADK parses this output: if it’s a tool call, the Runner executes the tool and
feeds the result back into the agent, possibly via an intermediate event; if it’s a final answer, it’s sent to the
user. LLM agents can also transfer control to other agents – for example, an agent might determine that
another agent is better suited to answer and output something indicating a transfer. ADK supports this via
agent-to-agent delegation, where an LLM agent’s output can instruct the Runner to direct the user’s query to
a different agent (especially in multi-agent systems) . This is often called LLM-driven delegation or
transfer. There are settings to control whether an agent is allowed to transfer to peers or back to its parent,
to avoid unwanted hand-offs .
•
33
•
34
•
24
24
•
35
36
37 38
39
• 40
37 41
•
42
43
42
32
44
6
In summary, LLM Agents are the brains that combine natural language understanding with action. They are
powerful for open-ended tasks, but require careful prompt design (instructions) and the right set of tools to
be effective.
Workflow Agents
Workflow Agents are a special category of agents in ADK that do not themselves use an LLM, but instead
implement a fixed control flow over a set of sub-agents . Think of them as orchestrators or directors –
they decide when and in what order other agents run, according to a predetermined pattern, rather than
deciding using AI. Workflow agents are useful for ensuring deterministic execution of multi-step workflows.
ADK provides three core workflow agent types :
SequentialAgent: executes sub-agents one after the other in a specified sequence (like a simple
pipeline) . Each sub-agent will run to completion (or yield control back) before the next one starts.
LoopAgent: repeatedly executes its sub-agent(s) in a loop until a certain condition is met . This
can be used for iterative refinement or polling tasks. Typically you’d include some logic or conditions
in a sub-agent’s result or state that the loop agent checks to decide whether to stop or continue.
ParallelAgent: runs all its sub-agents in parallel (concurrently) . This is useful when multiple
tasks can be done simultaneously, and the workflow agent can then gather results. ADK ensures
parallel agents gather outputs and handle synchronization at the end.
The structure of a workflow agent is simple: you create a workflow agent and give it a list of sub_agents
(child agents) to manage. You also specify the type (sequential, loop, or parallel) by choosing the
corresponding class. Under the hood, these workflow agents are themselves BaseAgent subclasses, but
their run() method is pre-defined to just orchestrate the children in the desired way. They do not call an
LLM for decisions – their behavior is deterministic based on their type and configuration .
Why use workflow agents? They provide predictability and structure . If you know your process must
have steps A -> B -> C in order, or must iterate N times, etc., you can enforce that with a workflow agent,
rather than relying on an LLM agent to figure it out (which might be inconsistent). They are crucial for
building larger applications where certain sequences must always happen (e.g., first verify user identity,
then answer question). Workflow agents also allow mixing deterministic flows with intelligent sub-tasks: for
instance, a SequentialAgent might first call an LLM Agent to analyze a request, then a second LLM Agent to
perform an action, then a third to summarize results. The sequence is fixed, but within each step the LLMs
do their flexible reasoning. This combination yields reliability (in the execution order) and flexibility (in the
individual steps) .
Workflow agents can be nested – e.g., a ParallelAgent might run several SequentialAgents in parallel, etc.,
allowing complex workflow graphs. They are effectively the building blocks for multi-step workflows in
ADK when you want explicit control flow.
Custom Agents
Custom Agents are user-defined agents that extend BaseAgent directly to implement any behavior not
covered by LLM or workflow agents . Creating a custom agent means you write the logic for the agent’s
45
46 47
•
48
• 49
• 47
50 51
52
53 54
55
7
run method (and optionally streaming run, etc.) yourself. This is the route to go when you have
specialized requirements or integrations that the built-in agent types can’t handle easily.
A custom agent could be something like: - An agent that interfaces with a non-LLM AI engine or a rulebased system. - An agent that implements a very specific control logic or business rule (beyond what
workflow agents allow). - An agent that perhaps represents an external process or hardware (for example,
an agent that encapsulates a robot’s behavior, not relying on language generation at all).
When building a custom agent, you override the execution method. In Python, for instance, you would
subclass BaseAgent and implement run_async_impl (and related methods) to yield events as needed
(there’s a well-defined way to produce events for outputs) . You also still give the custom agent a
name and can have sub_agents, so it can fit into the hierarchy. Custom agents can leverage all ADK services
(Sessions, State, Artifacts, etc.) programmatically – they just aren’t driven by an LLM.
ADK documentation provides patterns and even example templates for custom agents. For example, one
guide shows a StoryFlowAgent that custom-controls a branching narrative by managing sub-agents and
state in code . Essentially, custom agents are a powerful escape hatch: if the provided LLM or workflow
abstractions don’t fit your need, you can directly code the agent’s behavior. They do require more work
(writing and maintaining code), but give maximum flexibility.
A good practice is to start with LLM and workflow agents for as much as possible, and only drop down to a
custom agent for the pieces that truly need it. Even within a multi-agent system, you might have one
custom agent supervising some LLM agents, etc.
Multi-Agent Systems
One of ADK’s strengths is support for multi-agent systems (MAS) – where multiple agents collaborate to
solve tasks or form a hierarchy of responsibilities . Instead of a single monolithic agent trying to do
everything, you can compose specialized agents, each expert in one area, and have them coordinate. This
leads to more modular, maintainable designs (each agent has a focused role) and often better performance
(each sub-agent can be optimized for its specific task) .
In ADK, building a multi-agent system is straightforward: - Any agent can be initialized with a list of
sub_agents (child agents) . This establishes a parent-child relationship (a hierarchy). The parent agent
can call or delegate to its children as needed. ADK enforces that an agent can only have one parent (no
agent instance can be reused in two places) . - Typically, you might use a workflow agent as a top-level
orchestrator that runs various sub-agents in order, or an LLM agent that dynamically decides which subagent to invoke based on the query. In both cases, those sub_agents are part of its hierarchy and share the
same session context by default. - There is a special AgentTool construct that wraps an agent as a callable
tool. For instance, if Agent A has Agent B as a sub-agent, Agent A’s LLM could “call” Agent B by invoking an
AgentTool (essentially saying “Agent B, handle this input”). The output of Agent B would come back as if it
were a tool result. This is one mechanism for inter-agent communication in ADK . - LLM-driven
delegation: If you have multiple LLM agents at the same level (siblings) or children of a parent, an LLM
agent can decide to transfer a user query to another agent. ADK’s multi-agent support includes an agent
transfer feature, where an LLM agent, upon receiving a query, might conclude “this should be handled by
agent X” and effectively pass control to agent X (which could be a sibling or child) . This is facilitated by
including agent descriptions and names in the prompt so the LLM knows who can do what . You can
56 57
58
59 60
61
62
63
9
44
34
8
control transfer with flags (to disallow transferring to certain agents like parent or peers if that’s not
desired, to keep boundaries). - Shared session and state: By default, agents in a hierarchy share the same
session context (unless explicitly separated). This means a sub-agent can see the conversation history and
state up to that point. ADK allows coordination via the Session State – for example, one agent could set a
state variable that another agent later reads. It’s a simple way for agents to communicate outcomes or
information (besides directly passing via tool outputs). The multi-agent doc describes using
session.state as a communication channel .
Common multi-agent patterns that ADK enables include : - Coordinator/Dispatcher: a top-level agent
(often a workflow or an LLM with routing logic) delegates tasks to specialized sub-agents based on their
descriptions. E.g., a “Router” agent reads a user request and decides to invoke either the
“TravelBookingAgent” or “WeatherAgent” or “FinanceAgent” etc. Each sub-agent is focused and simpler. -
Sequential Pipeline: breaking a task into ordered stages handled by different agents (e.g., Agent A
processes input, then passes to Agent B for next step, etc.). This can be done with a SequentialAgent or via
an LLM that knows the chain of agents to call. - Parallel Fan-Out: using a ParallelAgent to have multiple
agents work simultaneously on different aspects of a problem, then gathering results. For example, one
agent summarizes a document while another extracts keywords at the same time. - Hierarchical Task
Decomposition: an agent (with an LLM planner) could spawn sub-agents for each subtask of a complex
goal. This is like recursively breaking down a problem among a team of agents. - Reviewer/Critic pattern:
one agent generates a solution, another agent critiques or evaluates it. For instance, an “answer generator”
agent and a “critic” agent that checks the answer’s quality or safety – they work in tandem (potentially
iteratively until the answer is good). - Iterative refinement: an agent might loop, improving an output each
time (maybe with a self-critique in between). This can be implemented with a LoopAgent or just a single
LLM agent that’s instructed to reflect and try again (and ADK’s Reflect-and-Retry plugin pattern, discussed
later, is relevant here). - Human-in-the-loop: ADK also supports involving a human agent in a multi-agent
system. For example, one pattern is having an AI agent consult a human agent (really just a placeholder
that requires human input) if it’s unsure or needs approval. There are even ways to enforce a policy where a
human must approve certain actions (like using a dangerous tool), effectively treating the human as part of
the agent team.
Multi-agent systems in ADK benefit from the framework’s unified session handling and tooling. By
composing agents, you also get modularity – each agent can be developed and tested in isolation and then
plugged into the larger system. ADK’s multi-agent support is a major feature for building scalable AI
solutions . Indeed, one of the key capabilities ADK advertises is the ease of building hierarchical multiagent architectures, enabling complex delegation and collaboration .
Agent Configuration (No-Code Agents)
While the above describes creating agents via code, ADK also offers a no-code / low-code approach called
Agent Config, which uses YAML files to define agents and their properties. The Agent Config feature allows
you to specify in a declarative config: - The agent type/class (LLM, Sequential, etc.) - Model, name,
description, instruction text - Tools (by reference to built-ins or by defining function code) - Sub-agents (by
referencing other config files) - etc.
Using YAML, one can build an entire multi-agent system without writing Python/TypeScript code for the
agent logic. This is useful for rapid prototyping or for non-programmers. ADK provides a Visual Builder tool
that can generate these YAML config files through a UI . Internally, the ADK runtime can parse an Agent
64
65
4
4
66
9
Config YAML to instantiate the specified agents and wire them together. The Agent Config reference details
all the YAML fields and syntax available (for example, keys like agent_class , instruction , tools ,
etc.). In essence, Agent Config is an alternative way to define the same agent structures described
above, but via configuration. It complements the programmatic approach – you can even mix, using YAML
for some parts and code for custom logic.
For a coding agent (like an AI coding assistant) reading this document, the main thing to know is that
behind the scenes, YAML-defined agents correspond to the same API calls you would do in code. It’s simply
a higher-level abstraction. The presence of Agent Config means ADK supports both code-defined agents
and declaratively-defined agents, giving flexibility in development workflows.
Tools Ecosystem and Integration
Tools are a cornerstone of ADK’s power, as they let agents interact with the world beyond their built-in
knowledge. ADK comes with a rich ecosystem of tools and the ability to easily add new ones:
Built-in Tools: ADK includes many pre-built tools across different categories, so you don’t have to
reinvent common functionalities. For example:
Generic/Gemini API Tools: Tools intended to complement LLM behavior, such as Code Execution
(allowing an agent to write and run code snippets, useful for math or data manipulation), Computer
Control (simulating operating system operations in a safe manner), and Google Search (to fetch live
information from the web) . These were initially aligned with Gemini’s developer features but are
available to any LLM agent in ADK.
Google Cloud Tools: Integrations with Google Cloud services . Examples: BigQuery tool (so
an agent can run SQL queries on BigQuery datasets), Bigtable tool, Spanner tool, Vertex AI Search
(enabling an agent to perform enterprise search via Vertex AI’s search capabilities), Cloud API
Registry (to lookup API specs), Apigee API Hub and Application Integration tools (likely enabling
the agent to find and call APIs published on Apigee), RAG Engine (Retrieval-Augmented Generation
engine for documents), MCP Database Toolbox (tools to query various databases through an MCP
server, discussed later), GKE Code Executor and Agent Engine Code Execution (for offloading code
runs to cloud infrastructure) . These tools allow agents to interface with cloud data and
operations securely.
Third-Party Tools: Connectors for popular external services . For instance: GitHub and GitLab
tools (likely to read issues or code, create PRs, etc.), Atlassian (Jira/Confluence operations), Notion
(read/write pages), Linear (task management), n8n (trigger workflows), Hugging Face (maybe
search models or datasets), PayPal (process payments), Qdrant (vector database queries), Agentic
UI (AG-UI) (integration with a UI framework) . Each comes with specific capabilities relevant
to that platform.
Tool Limitations: ADK documentation also addresses tool usage limitations or guidelines . For
example, tools might have rate limits, or the LLM might need to be guided not to overuse tools. The
Tool limitations section likely covers best practices like “don’t expose too many tools at once to the
agent, as it might confuse the LLM” or how to handle tool errors. The developer should be mindful of
the environment (an agent running code could potentially do dangerous things if not sandboxed –
ADK’s built-in Code Execution tool is sandboxed and constrained for safety).
•
•
10
• 67 68
69 70
• 71
71 72
• 73
10
Using Tools in Agents: When you attach tools to an agent (via code or config), ADK ensures that the
agent’s prompt has access to tool descriptions. The agent’s instruction should describe how and
when to use each tool . At runtime, if the agent decides to use a tool, it will output a structured
action (the exact format can vary by language but conceptually something like: an ActionEvent
with tool name and parameters). The ADK Runner intercepts this and calls the corresponding
function, then packages the result (or error) into an event that the agent can process next. Tools can
return various types of outputs (text, data, even binary if using artifacts). ADK supports longrunning tools as well – for instance, if a tool triggers a slow process (like a long database
query or an external job), the agent can yield control and wait, and the tool result can arrive
asynchronously. The framework will keep the session open until the result comes. This is advanced
usage but important for real-world applications (where not everything is instant).
Custom Tools: ADK makes it easy to define your own tools if the built-ins don’t cover your needs.
You have a few approaches:
FunctionTool: The simplest way – you can wrap a regular function or method as a tool. For example,
if you have a Python function def get_weather(city): ... , you can make it an ADK tool (with
a name and description) and give it to an agent. The agent’s LLM will then be able to call
get_weather when appropriate. ADK handles serializing the arguments and capturing the return.
You can define input/output schema or just rely on function signature. The Function tools overview
covers this in detail .
OpenAPI-based tools: ADK can generate tool interfaces from OpenAPI specs . This means if you
have an API with an OpenAPI description (like a REST API), ADK can auto-create a tool that calls that
API. The LLM agent could then call the API by invoking the tool, and ADK handles constructing the
HTTP request. This dramatically speeds up integration with external APIs by leveraging their
documentation.
MCP Tools: With the Model Context Protocol (MCP) integration, ADK agents can use tools served by
external MCP servers . For example, Google’s MCP Toolbox for Databases runs as a server
exposing database query tools; ADK can connect as a client and present those tools to the agent .
This way, if an enterprise has a separate service offering a suite of tools (via MCP), an ADK agent can
tap into those. Conversely, ADK can expose its own tools to others by acting as an MCP server. In
effect, MCP is about tool interoperability in a standardized way (more on MCP later).
Tool Authentication: Many custom or third-party tools require credentials (API keys, OAuth tokens).
ADK has a subsystem for Authentication where you can configure secrets safely and the tools can
use them . For instance, you might store a GitHub token in an environment variable or Vault, and
ADK’s GitHub tool will pick it up to authenticate API calls. The framework encourages not hardcoding
secrets but using config or .env files (like the generated project’s .env for API keys ).
Agent as a Tool: One powerful concept is that agents themselves can be used as tools (the
AgentTool mentioned before). Practically, this means you can take a fully-defined agent and give
it to another agent as if it were a function. For example, Agent A’s tool list might include an
agent_B_tool which, when invoked, actually runs Agent B with some input. The result from Agent
B is returned to A. This treats sub-agents as encapsulated capabilities. ADK handles the details of
invoking the sub-agent and waiting for its completion. From the perspective of Agent A’s LLM, it’s just
another action it can take (“call agent B with this task”). This design encourages modularity – you
•
37
9 74
•
•
75
• 76
•
77
78
•
76
79
•
11
can build small specialist agents and assemble them, rather than creating one giant agent with all
knowledge.
Tool Execution Modes and Confirmations: Some tools can be potentially risky (like executing code
or making payments). ADK provides patterns like Action Confirmation prompts , where the
agent is required to confirm an action (possibly via an extra prompt step like “Are you sure you want
to execute this code?”) before the framework actually runs it. This can be used to double-check with
the model or with a human for safety. Additionally, tools can have modes like test vs production (for
example, a tool might be set to a dry-run mode during testing). The Tool performance section likely
gives tips on designing tools that are efficient (maybe limiting output size, etc.) .
In summary, ADK’s tool ecosystem provides out-of-the-box integrations for many capabilities and a
framework to add anything else your agents might need. Equipping agents with tools turns them from
static Q&A bots into actionable agents that can search, calculate, fetch data, and perform operations .
As ADK’s docs put it, you can “equip agents with diverse capabilities: use pre-built tools (Search, Code Exec),
create custom functions, integrate 3rd-party libraries, or even use other agents as tools” . This flexibility
is one of the key advantages of ADK over simpler chatbot frameworks.
Context, Sessions, and Memory Management
Managing conversational context and memory is critical for agent quality, especially for multi-turn
interactions. ADK provides structured support for this:
Session: Every interaction with an agent in ADK takes place within a Session context . A session
typically corresponds to a single conversation or user session (for conversational agents), or a single
run of an agent for a task. The Session object accumulates all Events that occur (user messages,
agent responses, tool calls, etc.) forming the conversation history or activity log. When a new user
message comes in, ADK associates it with a session (either an existing one if continuing a convo, or a
new one if starting fresh). The agent (especially an LLM agent) will usually take into account the
session’s past events to generate a contextual response. Sessions can be short-lived (just one
question-answer) or long-running dialogues.
State (Short-Term Memory): Each session holds a State object (often a dictionary) that represents
the agent’s working memory for that session . The state can contain variables that the agent sets
or modifies during the conversation. For example, an agent might store the user’s name or a
previously found piece of info in state, to reuse it later. In prompt instructions, you can directly inject
state variables (ADK’s templating allows {var} to include a state value in the prompt ). The
state is ephemeral to the session; once the session ends, the state is typically cleared unless saved
elsewhere. ADK ensures consistency of state: it updates state at defined checkpoints, so the agent
doesn’t see partially updated state mid-reasoning . There is also a concept of “rewind sessions”
which likely allows developers to step back to a previous event/state in a debugging scenario
(essentially undoing events to retry a conversation from a certain point).
Long-Term Memory: If you want an agent to remember things across sessions (e.g., remembering a
user’s preferences next time they chat), you need persistent memory. ADK supports integration of
Memory services (like vector databases, key-value stores, or custom databases). The Memory
•
75
75
9
10
• 13
•
13
39
13
80
•
12
component can be configured so that when a session ends, important info is saved, and when a new
session for the same user begins, relevant info is retrieved and inserted into the session/state
. For instance, ADK could store an embedding of the conversation in a vector store and pull the
top relevant past facts when a new conversation starts (this would be akin to a memory recall). Or
simpler, just store profile data in a DB. ADK doesn’t mandate how to implement memory, but
provides hooks – e.g., you might implement a MemoryProvider that the agent can query. The
design allows the developer to plug in what makes sense (perhaps no memory for stateless agents,
file or DB for others). The State and Memory Management capability is highlighted as a key feature
of ADK , where short-term state is handled automatically and longer-term memory can be
integrated as needed.
Context Window Management: LLMs have limited context windows. ADK’s context management
features help keep relevant information in the prompt while omitting or compressing less relevant
history. We already mentioned Context Caching – ADK can cache certain parts of context (like the
static system instruction or long background info) so that it isn’t re-sent every turn, but the model
still knows it. Context Compression – ADK can use a summarization approach for older messages:
for example, after 10 turns, compress turns 1-5 into a summary event to save space . These
techniques are available to developers if they encounter context limit issues. Additionally, ADK likely
gives control over which events to include in the prompt. You might not always include the entire
history – maybe only the last user question and the agent’s answer are needed for certain simple
tasks. The agent’s configuration can specify an include_contents or similar parameter to finetune this . This helps manage the trade-off between full context (which ensures maximum
coherence) and shorter context (which can reduce prompt size and avoid hitting limits).
Vertex AI Express Mode: In the context of memory and sessions, ADK documentation mentions
Vertex AI Express Mode . This likely refers to a specialized mode when using Vertex AI’s LLMs
where the conversation state is managed by Vertex AI’s system (maybe for low-latency or stateless
calls). Express Mode might limit how much history you can pass (to keep interactions fast), thus
requiring ADK to do some memory optimization. Essentially, if enabled, ADK might compress context
more aggressively or rely on an external memory. It’s a model-specific detail – if using Vertex AI’s
high-speed endpoints, you may trade off context length for speed, and ADK provides support for
that configuration.
Sessions & Multi-Agent: In multi-agent scenarios, sessions can be shared among a hierarchy. By
default, sub-agents inherit the session of their parent, meaning they log events to the same session
and share state. This is convenient because it means if Agent A calls Agent B, all their interactions are
in one timeline. However, ADK might also allow isolating sub-agents if needed (maybe starting a
fresh session for a sub-agent if you wanted it separate – though that’s less common). When thinking
of memory: if agents share a session, they also share the short-term memory state, enabling them
to communicate via that state as noted. Long-term memory might be shared if it’s user-specific.
Artifacts & Session: Artifacts (like files or images) are often tied to sessions. For example, if an agent
in session X downloads a PDF and saves it as an artifact, that artifact is associated with session X
(and possibly with the user). ADK likely provides an artifact store keyed by session or user. The agent
can later retrieve the artifact by name in the same session (or future sessions if allowed). This ties
into memory because artifacts are a form of external memory (for non-text data).
81
16
82
•
18
43
•
83
•
•
13
Event History Usage: ADK gives you programmatic access to events. An agent (especially a custom
agent or in a callback) can retrieve past events from the Session if needed. For instance, an agent
could scan the history to see if the user already provided certain info. Or evaluation scripts might
iterate through events to compute metrics. The event history is also used in evaluation (comparing
expected vs actual events).
In short, ADK tries to manage the conversation history and state such that agents can focus on what to do,
not how to preserve context. By automatically handling session logs, providing state and memory
abstractions, and tools for context compaction, ADK covers the full spectrum of context management
challenges in agent development.
Execution Flow and the ADK Runtime
When an agent runs, the ADK runtime orchestrates everything via its event loop and Runner (or Agent
Runtime engine). Understanding the execution flow is key to working effectively with ADK:
Core Idea of the Event Loop: ADK’s agents operate in a loop of reading input events and producing output
events until completion . For a simple conversational turn, the sequence might be: 1. A User message
event is created (with the user’s input text). 2. The Runner passes this event to the agent’s run() method.
3. The agent processes it (using LLM or custom logic). If it’s an LLM agent, it formulates a prompt from
instruction + context and calls the model. 4. The agent’s decision comes out. Suppose the agent decides to
use a tool (say Search ). Instead of directly replying, it yields a Tool invocation event indicating “I want to
use Search with query X”. 5. The Runner sees this event, pauses the agent’s flow, and executes the Search
tool (which might involve calling an API). 6. The tool returns with a result (e.g., search results text). The
Runner creates a Tool result event and feeds it back to the agent. 7. The agent resumes (it receives the
tool’s output, often injected into the LLM prompt for the next model call) and continues reasoning. It might
use multiple tools in sequence or loop as needed. 8. Eventually, the agent produces a Final answer event
(an agent reply to the user). 9. The Runner outputs that to the user and the turn ends.
Throughout this, each event is logged to the session. The Runner’s role is to act as the orchestrator that
makes sure every output from the agent is handled appropriately: if it’s a message, send it out; if it’s an
action, execute it; if it’s a special directive (like delegate to another agent or end-of-dialog), handle that .
The Runner also manages things like timeouts (if an agent or tool takes too long), error catching (if a tool
throws an exception, it can create an error event), and state updates (committing the agent’s state at turn
boundaries).
Asynchronous, Streaming Execution: ADK is built with async execution in mind. Agent run methods are
asynchronous generators (in Python, for example, async *run_async_impl() yields events) . This
allows an agent to produce intermediate results (like stream partial responses) or to await tool results
without blocking the entire program. Streaming vs non-streaming: If an agent or model supports
streaming tokens (partial output), ADK can handle that (emitting events marked as partial until completion)
. The developer can choose to run an agent in live mode (streaming) or async mode (one-shot). The
event loop takes care of assembling partial outputs into final ones if needed. ADK’s native streaming
support means you can have agents that stream their answers word-by-word to the UI or support audio
streaming etc., with minimal configuration .
•
11
11
84
85
86
14
Invocation and Yielding: Every time an agent is invoked (by Runner or by another agent), an Invocation
context is created (with an invocation ID, etc.). The agent goes through its reasoning and yields events.
There is a clear separation between what the agent does (deciding actions, yielding events) and what the
Runner does (executing those actions, providing the results) . This separation makes it easier to test
components and also to trace what happened after the fact.
Runner and Services: Under the hood, the Runner works with various services – e.g., SessionService (to
manage session data), Model service (to call LLM APIs), Tool service (to manage tool registry and calls),
Memory service, Artifact service, etc. These can be thought of as subsystems of the runtime . For most
developers using ADK, you won’t interact with these services directly; you configure them via ADK settings
(for example, provide your API keys so the model service can call the model, or configure where artifacts
should be stored).
Step-by-Step Breakdown: The ADK docs likely have a detailed breakdown of an event loop iteration . To
summarize: - Step 1: Runner takes next pending user input (or starts agent if proactive agent). - Step 2:
Runner calls agent’s run method with the input (in context of session). - Step 3: Agent (could be LLM,
workflow, or custom) processes. If LLM, maybe one forward pass yields either an answer or an action. If
workflow, it might immediately invoke a sub-agent. - Step 4: If agent yields a sub-agent invocation (for
workflow) or a tool invocation event, Runner handles that: runs the sub-agent or tool. - Step 5: Insert result
event back to agent if needed and resume agent. - Step 6: Once agent yields a final message or indicates it’s
done, Runner returns control, possibly waiting for any streaming to finish, and finalizes the session state.
Important Behaviors: ADK ensures that after each turn, the conversation State is updated (committed)
only when the agent has finalized its response . This prevents what they call “dirty reads” – the agent
reading a state update it made mid-turn that wasn’t meant to be seen until next turn . Also, events are
stamped and ordered to maintain a reliable history.
Error Handling: If a tool call fails (exception or API error), ADK will typically produce an error event. The
agent can be configured to handle or ignore errors. LLM agents might see the error text and decide what to
do (maybe apologize or try something else). Workflow agents might have error-handling sub-flows. ADK
doesn’t crash the whole system on a tool error; it surfaces it as part of the conversation flow, which is very
useful for robustness.
The execution model in ADK is complex under the hood but provides a logical, traceable flow for
developers. You can follow each step in the Developer UI (each tool call and response appears as its own
event), making debugging much easier. This structured loop is another aspect that makes agent
development more like classical programming: you can step through what the agent did like a debugger,
rather than treating the LLM as a black box.
87
11
88
89
89
15
Developer Tools and Interfaces (CLI, UI, APIs)
ADK was built with developer productivity in mind. To that end, it provides several interfaces and tools to
help you develop, test, and debug your agents:
Command-Line Interface (CLI): When you install ADK (for example via
pip install google-adk for Python or npm install @google/adk for TypeScript), you
gain access to an adk command-line tool. This CLI can:
Scaffold new projects: Using adk create <project_name> to generate a template agent
project . For example, adk create my_agent will create a folder my_agent/ with essential
files – typically an agent.py (or equivalent) that has a basic agent example, an .env for
environment variables (like API keys), and some config files . This jumpstarts development by
giving you a working agent to modify.
Run agents in CLI mode: adk run <project_name> launches an interactive console for the
specified agent . In this mode, you can type messages as the user and see the agent’s replies in
your terminal. It’s useful for quick iterative testing. The CLI runner will output each turn, and possibly
additional info like tool logs, in a text format. This mode uses the same event loop but presents it in
a simplified chat format. Figure: below shows an example of running an ADK agent via the CLI, where the
user asks a question and the agent uses a tool then responds.
Developer Web Interface (Dev UI): ADK provides a built-in web-based UI for debugging and testing
agents. You can start it by running adk web --port 8000 (for example) . This launches a local
web server that you can open in a browser (default http://localhost:8000). The web UI features:
A chat interface to interact with your agent (select which agent if multiple are loaded).
A real-time view of events and agent reasoning. Typically, one pane shows the conversation, and
another pane might show a step-by-step trace, including tool invocations, intermediate thoughts (if
enabled), state changes, etc. This is extremely helpful to visualize the agent’s decision process.
Controls to reset the session, adjust configs, or inject test scenarios.
•
90
•
91
92
•
93
•
94
•
•
•
16
Figure: ADK’s Developer Web UI, showing a chat with the agent and a sidebar trace of events and state. The dev UI
allows inspecting each step (user message, agent action, tool result, etc.), which is invaluable for debugging agent
behavior.
The web interface is meant for development and debugging only (not a production deployment UI) . It
accelerates debugging by letting you see exactly what the agent is doing under the hood. For instance, you
can watch the agent’s prompt, see when it calls a tool, and what the tool returned, all live. The UI also
supports running evaluation scenarios, perhaps, and other utilities to test your agent systematically.
Agent API Server: ADK can run an API server so that your agent can be accessed via HTTP requests
(REST API) . By using adk api (or the programmatic equivalent), you can host endpoints to
interact with the agent – for example, a POST /invokeAgent that takes a user query and returns
the agent’s answer (and possibly the event log). This is useful if you want to integrate the agent into
an application (mobile app, website backend) as a service. The REST API reference covers the
endpoints and formats . Typically, the API server will allow starting sessions, sending messages to
sessions, retrieving events or status, etc. It might also allow controlling the agent’s config via HTTP.
Essentially, ADK can act as a ready-made backend for your agent without you writing a Flask/Express
app from scratch.
Resume and Runtime Config: ADK supports resuming agents and configuring runtime behavior via
CLI or API flags. Resume Agents refers to reloading an agent’s state from a saved checkpoint or
continuing a paused session . For example, if an agent was mid-conversation and the process
was restarted, you could resume from the last event rather than start over (assuming you saved the
session events to a store). Runtime Config allows tweaking settings like logging verbosity, model
timeouts, etc., often via a config file or CLI parameters, without changing code . This might
include toggling streaming on/off, switching model endpoints, enabling developer modes, etc.
Observability Integrations: For production or advanced testing, ADK integrates with various
observability and MLops tools :
Logging: ADK can pipe logs to console or to Google Cloud Logging, etc., and you can control log
levels (to see debug info or only warnings).
Tracing: Integration with Cloud Trace allows tracking execution timelines of agent runs on Google
Cloud .
Analytics: There’s support for logging conversation data to BigQuery for analysis . This could
help analyze user-agent interactions in aggregate (e.g., success rates, frequent user questions, etc.).
AgentOps: A concept in ADK referring to operational aspects of running agents (likely includes
monitoring performance, continuous evaluation, etc.). Possibly integrated with Google’s Agent
Operations tooling.
MLFlow, Phoenix, Arize, W&B Weave, Monocle: These are third-party or open-source tools for ML
experiment tracking and dataset analysis . ADK can work with them to, for example, log each
conversation turn as a data point (with metrics) in MLFlow, or use Phoenix/Weave to analyze where
the agent might be failing. Freeplay might be a way to randomly simulate conversations to test the
agent’s resilience.
95
•
96
97
•
98
96
•
99 100
•
•
101
• 101
•
•
100 99
17
By hooking into these, developers can monitor their agents in production, get insights into how they’re
performing, and diagnose problems. For instance, Arize AI could be used to detect drift or quality issues in
the agent’s responses over time.
Community and DevX: ADK has community resources (like example projects, codelabs, and likely a
dedicated forum or Reddit as seen in search results). The Community Resources section (if any)
might list where developers can ask questions or share tools. The ADK team also provides
Contributing guides for those who want to extend the framework itself .
To summarize, ADK doesn’t just drop a library on you – it provides a full developer experience: scaffolding
your project, easy local testing via CLI and web UI, detailed debugging info, and hooks into DevOps/MLOps
pipelines. This makes the lifecycle of agent development (build -> test -> evaluate -> iterate -> deploy ->
monitor) much more manageable.
Deployment Options
Once you have an agent (or agent system) built and tested, ADK supports multiple ways to deploy it in realworld settings:
Local Deployment: You can always run the agent on your local machine (or a dedicated server)
using the provided runtime (CLI or API server). For a small-scale or internal application, simply
launching adk api on a VM might suffice. However, for scaling and reliability, you’d look at
containerization or cloud services.
Vertex AI Agent Engine: Google’s Vertex AI includes an Agent Engine service – this is a managed
environment to deploy and scale AI agents. ADK is designed to integrate with Agent Engine for easy
cloud deployment . Essentially, you can take your ADK agent definitions and deploy them to
Vertex AI, where Google handles the infrastructure (scaling, high availability, etc.) and also provides
additional features like safety filters, monitoring, and optimization. The Standard deployment guide
describes how to package and deploy to Agent Engine . There might be an Agent Starter
Pack which is a template or set of Terraform scripts to quickly get an agent running on Vertex AI
. Also, Test deployed agents likely refers to tools for validating the agent once deployed (maybe
a UI or API to ping it) . Using Agent Engine is ideal if you are in the Google Cloud ecosystem – it
can seamlessly connect with other GCP services (like using service accounts for tools, or storing
artifacts in GCS, etc.). It’s effectively “serverless” agent hosting.
Cloud Run / GKE / Custom Container: If you prefer or need to manage your own deployment, you
can containerize your ADK application. ADK is just a library running in your code, so you can package
it into a Docker container. Cloud Run (a serverless container service on GCP) can then run that
container, autoscaling it based on request load . This is a simple way to deploy an API server for
your agent without worrying about servers. GKE (Google Kubernetes Engine) is another option for
more control – you’d run a Kubernetes deployment containing your agent service . And of course,
you could deploy on any Kubernetes or VM environment on other cloud providers too. ADK doesn’t
lock you in – since it’s not tied to Google Cloud specifically (it can run anywhere), you’re free to deploy
on AWS, Azure, or on-premise if needed. The main thing is to ensure the machine/container has
network access to the required model endpoints and API keys configured.
•
102 103
•
•
104
105 106
107
107
•
108
109
18
Scaling and Concurrency: In deployment, you’ll consider how to handle multiple simultaneous
conversations. ADK’s design supports multi-threaded or async handling of multiple sessions at once
(especially if using the API server). On something like Cloud Run or Agent Engine, you can allow
concurrent requests and the event loop will manage each session separately (by session IDs). If
heavy computations are involved (like big model calls), you might scale out horizontally (multiple
instances). Because ADK has state per session that can be stored in memory or external store, it’s
stateless enough to scale (for long-term memory you’d use an external database). Tools that require
persistence (like a database connection) can be handled carefully (like re-connect on each invocation
or use connection pools).
A2A Protocol (Agent-to-Agent): ADK introduces an Agent-to-Agent Protocol (A2A) which is a
method for agents to communicate across network boundaries. If you have agents running in
different processes or even different organizations, A2A defines a standard request/response
format. ADK can expose an agent via A2A (essentially making it a service another agent can call), and
conversely consume an external agent via A2A . This is more of a specialized deployment
scenario – think of microservices for agents. One ADK instance could call another as an A2A tool. The
documentation provides quickstarts for exposing and consuming A2A in Python and Go . In
practice, A2A might use HTTP or gRPC to let agents make requests of each other in a standardized
way (with proper authentication). This can facilitate multi-agent ecosystems at scale, where not all
agents run in the same process or even same platform.
Live (Bi-Directional) Streaming: In deployments involving real-time user interaction (like voice
agents or interactive GUIs), ADK’s streaming support is key. The Bidi-Streaming features allow an
agent to handle streaming input/output over a persistent connection (WebSocket or gRPC
streaming). For example, an agent could stream partial responses to a web client, or handle an audio
stream from a user (ASR output as it comes). ADK has a series of guides on building streaming
agents and configuring their live behavior. Deployment of streaming agents might require
infrastructure that supports websocket or gRPC (e.g., a web server or specialized API gateway). The
Streaming Tools section indicates ADK even has tools to manage audio and video as part of
streams. If your use case is a voice assistant, you would deploy the agent with streaming endpoints
so it can continuously listen and respond.
Security in Deployment: When deploying, especially via Agent Engine or Cloud Run, you’ll want to
secure your agent. ADK docs mention security best practices like authentication for endpoints,
ensuring API keys and secrets are properly set (usually via environment variables, not hardcoded),
and using cloud IAM where possible. Also, if agents can execute code or use powerful APIs, restrict
those capabilities in production (e.g., maybe disable the code execution tool, or restrict filesystem
access). We’ll touch more on safety in the next section, but from a deployment perspective, running
an agent in a sandboxed environment (like Cloud Run, which has nice isolation) is recommended.
In summary, ADK makes it deployment-ready by supporting containerization and cloud integration .
Whether you run locally for testing, or scale up globally on Google Cloud, the framework adapts. Many
developers will find Vertex AI’s Agent Engine the most convenient if already on GCP, as it is designed to host
ADK agents with minimal fuss. But the open design of ADK ensures you’re never locked in – you can deploy
anywhere you can run the language runtime. This flexibility is important for integrating agents into existing
systems and workflows.
•
•
110
111 112
•
•
104
19
Evaluation and Testing Framework
Building an agent is half the battle – you also need to evaluate it to ensure it meets quality and
performance goals. ADK includes built-in support for evaluating agents in a systematic way :
Evaluation Datasets (Multi-turn): You can create evaluation scenarios for your agent, which can be
multi-turn conversations or single-turn queries. ADK likely provides a format (maybe JSON or YAML)
to specify test cases: a sequence of user inputs and the expected agent outputs or behaviors. For
example, a test might say: User says X, agent should eventually reply with Y and use Tool Z at least once.
These scenarios can cover edge cases, typical happy paths, and failure conditions.
Criteria and Metrics: The Criteria section of the docs suggests you can define evaluation criteria
. This could be as simple as exact match of expected answer, or more complex like a scoring
function (e.g., semantic similarity, correctness check). ADK might allow you to plug in custom criteria
code or use language model-based evaluation of the agent’s answer (like using another model to
score quality). Criteria could include: accuracy, factuality, politeness, safety compliance, etc.,
depending on the domain. For tools, criteria might check if the correct tool was used.
User Simulation: The User Simulation part indicates ADK can simulate user interactions for testing
. This might mean having a scripted user agent or just reading from a prepared dialogue script.
In essence, you can have ADK automatically feed a series of messages to your agent (as if a user
were talking), and then compare the agent’s responses to expected responses. This is useful for
regression testing – after updates, you run the evaluation suite to see if anything broke or improved.
Running Evaluations: ADK’s CLI or UI likely has commands to run these evaluation suites. Possibly
adk eval path/to/tests which will run through all scenarios and output a report. The
Developer UI might also have an evaluation mode where you pick a test case and watch it play out
live. This can be very insightful (you see where the agent deviates from expected behavior). The
results can include pass/fail per test and aggregated metrics.
Automated Metrics vs Human Eval: ADK’s evaluation tooling is geared towards automation –
running many tests quickly to catch issues. Of course, human evaluation (reviewing transcripts,
rating responses) is also important; ADK facilitates capturing transcripts (with event logs) that can be
reviewed. The integration with things like Phoenix or Weave suggests you can do dataset analysis
on where the agent is underperforming. For example, log all cases the agent said “I don’t know” and
see if those were valid or if it missed something.
Continuous Evaluation: In a deployed context, you might use ADK’s evaluation features for
continuous monitoring. For instance, schedule a daily run of a set of critical queries to ensure the
agent still handles them (this can alert you if a model update changed outputs). If integrated with CI/
CD, after each change to the agent’s code or prompts, run the eval suite and fail the pipeline if major
regressions occur. ADK’s emphasis on evaluation indicates they expect developers to treat agent
behavior testing with similar rigor as software unit tests.
Trace Analysis: When tests fail, you can use the event trace to diagnose the issue. Maybe the agent
chose a wrong tool due to an ambiguous instruction – you’d see that in the events. Or maybe a new
113 114
•
•
115
•
115
•
•
•
•
20
model version responds in a different style that doesn’t match the expected output exactly – you
might then update the criteria to allow that variation or adjust the prompt to enforce a format.
By providing evaluation components, ADK encourages a test-driven approach to agent development:
define what correct behavior looks like and let the framework help you verify it regularly . This is crucial
given how non-deterministic and complex AI agent behavior can be. It’s not just about getting one good
demo; it’s about consistently meeting requirements across many scenarios, and ADK gives the tools to
measure that.
Safety and Security Considerations
Building powerful agents comes with responsibility to ensure they behave safely and securely. ADK
documentation dedicates a section to Safety and Security best practices for AI agents. While the actual
implementation of safety is often application-specific, ADK provides patterns and hooks to assist developers
in making agents trustworthy :
Risk Assessment: The docs suggest starting with a risk assessment – i.e., understand what
could go wrong given your agent’s capabilities and domain. For example, if an agent can execute
code or make financial transactions via tools, that’s high risk and needs strict safeguards. ADK can’t
do this thinking for you, but it reminds you to plan for it.
Content Safety (Filtering): Likely, you’ll want to prevent your agent from producing harmful or
sensitive content. ADK itself might not ship with a content filter, but it provides places to integrate
one. For instance, you could use a callback after the LLM generates a response to check it against a
list of banned words or an AI-based toxicity classifier. If it fails, you could either sanitize the response
or trigger a “reflect & retry” flow (see below). If using Google’s models like Gemini, some safety
filtering might be built-in at the model API level as well (e.g., certain requests might be blocked or
certain responses filtered). ADK would surface those as errors or special events which you should
handle (maybe apologize to the user if something can’t be answered for safety reasons).
Tool Use Safety: For tools that have side effects (like file system, code execution, external APIs), ADK
encourages patterns like action confirmations . This could be an extra step where the agent (or
a human) must confirm a particularly sensitive action. For example, before performing a
delete_database tool, require a human approval or a secondary LLM check “Is this request
legitimate?”. ADK’s plugin/callback system can implement such policies globally. The Tool limitations
section likely also includes advice such as limiting the tools available to the agent only to those
necessary (principle of least privilege), and perhaps capping the number of tool uses in a single
session to prevent runaway loops.
“Reflect and Retry” Pattern: ADK includes a plugin example called Reflect and Retry . This is a
safety technique where after producing an answer, the agent (or another helper agent) reflects on
whether the answer might be problematic (wrong, unsafe, etc.), and if so, the agent gets a chance to
try again. In practice, this might be implemented via a callback that uses an LLM prompt like
“Evaluate the above response. Does it follow the instructions and avoid forbidden content?” If the
evaluation is negative, the agent can be prompted with additional guidance to correct itself. This can
113
116 117
• 118
•
•
75
• 119
21
improve reliability and safety by giving the agent a second pass to fix issues. The plugin likely
provides a template or a ready component to do this without custom coding everything.
Secure Deployment: Using secure channels (HTTPS) for any agent API, storing API keys in .env or
secret managers (and not logging them), and using Google Cloud’s security features if on GCP (like
restricting Cloud Run with IAM, etc.) are standard practices. ADK doesn’t manage deployment
security but ensures that, for example, API keys are easy to manage (the scaffolding uses an .env
file and suggests how to set the GOOGLE_API_KEY for Gemini ). Developers should ensure the
.env or config with secrets is not exposed.
Sessions & Privacy: If your agent stores session data or uses memory, consider privacy implications.
ADK provides the tools to store user data (state, memory, artifacts) – it’s up to you to handle it per
your privacy policy. E.g., wipe sessions after some time, don’t log sensitive user info to external
analytics inadvertently, etc. The Session & Memory design allows you to plug in encrypted stores or
avoid storing data long-term if not needed.
MCP and External Tools Security: If you connect to external MCP servers or APIs, authenticate
those connections and validate the data received. The Model Context Protocol is powerful (giving
your agent external abilities), but you should trust the source of those MCP tools. ADK’s integration
likely has options to whitelist certain tool URLs or require tokens for MCP connections .
Limiting Model Capabilities: Broad LLMs can sometimes do things you might not expect. If you
want to sandbox the agent’s creativity, you can use strict prompts and instructions to constrain it
(“If the user asks for forbidden info, respond with a refusal.” etc.). ADK allows very elaborate
instruction prompts, so use them to bake in your safety rules. Also, consider using smaller or more
fine-tuned models for certain tasks if that reduces risk (for example, a model fine-tuned not to
output code unless certain conditions are met).
Testing for Safety: Use ADK’s evaluation to include safety tests. E.g., have test inputs that try to
prompt the agent into giving disallowed outputs and verify it correctly refuses. Also test that it
doesn’t do actions it shouldn’t (maybe simulate a prompt that tries to trick the agent into running a
dangerous tool – the agent should either refuse or ask for confirmation).
In essence, ADK gives you the hooks and guidance to implement safety – but it’s up to the developer to use
them correctly. The framework’s goal of making agent development like software development extends to
safety: you should incorporate safety at design time (like threat modeling), during development (like
callbacks for monitoring), and testing (like evaluation scenarios for safety). ADK’s documentation and
plugins (such as reflect-and-retry, action confirmation) serve as starting points or examples for common
safety measures in agent systems.
Getting Started with ADK (Setup and Usage)
To round out this overview, here is how one would typically set up and begin using ADK:
Installation: Install ADK for your chosen language: - Python: pip install google-adk . (It’s
recommended to do this in a virtual environment .) - TypeScript/Node: npm install @google/adk
•
79
•
•
120
•
•
121
122
22
. - Go: go get google.golang.org/adk . - Java: add the Maven dependency
com.google.adk:google-adk:<version> (or Gradle equivalent) . Each language’s ADK is aligned in
features, though versions may differ. Ensure you have a relatively recent version (e.g., ADK Java v0.5.0,
Python v0.1.x as of 2025 based on release notes ).
Project Setup: For Python (and similarly for others if provided), use the ADK CLI to create a new project
scaffold:
$ adk create my_agent
This will create a directory my_agent/ with a basic agent.py that defines a simple agent . For
example, it might set up an Agent (LLM agent) named "root_agent" with a default instruction and no tools
yet. There will also be an .env file for API keys . Open the agent.py – you’ll see how an agent is
constructed in code (this is a great starting point to modify).
Configure your model credentials: If you plan to use a model like Gemini or Vertex AI, you need API
credentials. For Gemini (Google’s model via the PaLM API), you need a Google API key. ADK scaffolding
includes an .env file; put your API key there, e.g.: GOOGLE_API_KEY="YOUR_API_KEY" ADK will
read this (the exact method may vary, but typically the ADK Python library will look for environment var
GOOGLE_API_KEY or similar). For other models like OpenAI, you’d set those keys accordingly (check ADK
docs for model config specifics ).
Define your agent’s behavior: Edit the agent definition. For an LLM agent, you’ll want to specify: - The
model (e.g. "gemini-3b" or any supported model name). - The name (e.g. "root_agent" or
something descriptive). - The description (especially if you will have multiple agents). - The
instruction (system prompt). This is where you encode what the agent should do. Start with a clear
instruction. For instance: "You are a helpful assistant that answers questions about our product. Always greet
politely and provide concise, accurate answers. If a question is unclear, ask for clarification." Tailor this to your
use case. - Any tools : If your agent needs tools, import or define them and add to the tools=[...]
list. For example, to add a simple tool: python
 def get_current_time(city: str) -> str:
 # ... (implementation) ...
 return current_time_in_city
 root_agent = Agent(..., tools=[get_current_time]) Remember to update the instruction to
tell the agent about this tool (when to use it) .
For a Workflow agent or multi-agent, you might define multiple agents in code and then combine them.
E.g., create two LLMAgents and then a SequentialAgent with sub_agents = [those two].
Running the agent locally: Use the CLI to run: - Interactive CLI: adk run my_agent will drop you into a
console chat with root_agent . Try typing a message to see the response. You’ll see outputs and
possibly debug info. - Web UI: adk web --port 8000 starts the dev server . Open the browser, select
your agent, and converse through the UI. Use this to watch the agent’s step-by-step reasoning and adjust
your agent as needed.
121 121
123
124
91
92
79
125
37
93
126
23
Iterate: Based on testing, refine the agent’s instruction, adjust tools, or add callbacks. You might realize the
agent needs knowledge – perhaps integrate a search tool. Or the agent is too verbose – adjust the
instruction or model parameters. This iterative loop is normal.
Build upon it: Explore ADK’s tutorials, like the Multi-Tool Agent and Agent Team guides , to incrementally
learn new features. For example, a multi-tool agent quickstart will show how to incorporate multiple tools
and get more complex behavior. An agent team tutorial might show setting up a multi-agent system for a
use case.
Deploy when ready: Once satisfied, decide on deployment. If going with Vertex AI Agent Engine, package
your agent (maybe as a Docker or via gcloud command as per ADK docs) and deploy following the guide
. If containerizing to Cloud Run, you’ll write a small server (or use adk api ) in your app, containerize,
and deploy to Cloud Run.
Monitor and evaluate: Set up evaluation scripts as described to test critical interactions. Also, use logging
or the dev UI to monitor behavior in staging. Over time, update your agent with new tools or improved
prompts, and use the evaluation suite to ensure you’re improving quality without regressions.
Keep up-to-date: ADK is actively developed (with versions 0.x as of 2025 for different languages, indicating
it’s early but evolving). Watch for new releases – they often bring new features or improvements (e.g., ADK
TypeScript v0.2.0 release noted adding features ). The documentation site has a Release Notes section
 which is worth checking occasionally to understand changes. Also, the Community Resources can be
helpful for tips or solving issues others have faced.
By following these steps and utilizing ADK’s comprehensive documentation, a developer or a coding agent
like Claude can gain a deep understanding of how to work with ADK. The combination of conceptual clarity
(from core concepts and patterns) and practical tooling (CLI, UI, etc.) makes ADK a powerful framework for
agent development, fostering the creation of sophisticated, reliable, and safe AI agents .
Index - Agent Development Kit
https://google.github.io/adk-docs/
Technical Overview - Agent
Development Kit
https://google.github.io/adk-docs/get-started/about/
Agents - Agent Development Kit
https://google.github.io/adk-docs/agents/
LLM agents - Agent Development
Kit
https://google.github.io/adk-docs/agents/llm-agents/
Workflow Agents - Agent Development Kit
https://google.github.io/adk-docs/agents/workflow-agents/
127
104
128
102
129 130
1 2 10 104 116 117 121 123 124 128 129 130
3 4 5 6 8 9 11 12 13 14 15 16 17 18 19 20 21 22 25 27 67 68 69 70 71 72 73 74 75 76
80 81 82 83 86 99 100 101 102 103 105 106 107 108 109 111 112 113 114 119 127
7 28 29 30 55
23 24 26 31 32 33 34 35 36 37 38 39 40 41 42 43 44 96 98 115
45 46 47 48 49 50 51 52 53 54
24
Multi-agent systems - Agent Development Kit
https://google.github.io/adk-docs/agents/multi-agents/
Custom agents - Agent Development Kit
https://google.github.io/adk-docs/agents/custom-agents/
Python - Agent Development Kit
https://google.github.io/adk-docs/get-started/python/
Model Context Protocol (MCP) - Agent Development Kit
https://google.github.io/adk-docs/mcp/
Event Loop - Agent Development Kit
https://google.github.io/adk-docs/runtime/event-loop/
Safety and Security for AI Agents - Agent Development Kit
https://google.github.io/adk-docs/safety/