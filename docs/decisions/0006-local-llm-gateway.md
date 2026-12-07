# 0006. AI: on-prem LLM behind one gateway

- **Status:** Accepted (template default, 2026-12-07)
- **Date:** 2026-12-07
- **Related:** [Architecture](../architecture/index.html)

## Context

Teams want AI features, but data must stay inside the organization and models must not get access to systems.

## Decision

All model calls go through `ILlmGateway` (Microsoft.Extensions.AI, OpenAI-compatible) to on-prem runtimes only (Ollama/llama.cpp in development, vLLM in production); a startup rule refuses other hosts. Profiles set model, token budget, timeout and concurrency. The LLM never accesses the database, files or processes (architecture test). System prompts are fixed in code; user text only in user messages; output is untrusted. Logs keep metadata only. A fake model serves development and tests.

## Consequences

- Positive: no data leaves; models are swappable; safe defaults.
- Negative: local models are weaker than cloud models; GPU capacity must be planned.
- Follow-up: RAG and tool use need their own ADRs (permission filtering, allow-listed read-only tools).

## Alternatives considered

| Option | Why not |
|--------|---------|
| Cloud LLM APIs | data leaves the organization |
| Calling Ollama directly from modules | no central limits, logging rules or host guard |
