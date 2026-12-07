import json
from collections.abc import AsyncIterator

import httpx


async def events(response: httpx.Response) -> AsyncIterator[dict]:
    event_name = "message"
    data: list[str] = []
    async for line in response.aiter_lines():
        if not line:
            if data:
                raw = "\n".join(data)
                try:
                    payload = json.loads(raw)
                except json.JSONDecodeError:
                    payload = {"data": raw}
                if isinstance(payload, dict):
                    payload.setdefault("type", event_name)
                    yield payload
            event_name, data = "message", []
        elif line.startswith("event:"):
            event_name = line[6:].strip()
        elif line.startswith("data:"):
            data.append(line[5:].lstrip())
    if data:
        try:
            payload = json.loads("\n".join(data))
        except json.JSONDecodeError:
            payload = {"data": "\n".join(data)}
        if isinstance(payload, dict):
            payload.setdefault("type", event_name)
            yield payload
