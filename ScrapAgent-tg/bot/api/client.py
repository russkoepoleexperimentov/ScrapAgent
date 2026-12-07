import asyncio
import time
from collections.abc import AsyncIterator
from typing import Any

import httpx

from bot.api.sse import events
from bot.storage.repository import Repository


class BackendError(RuntimeError):
    pass


class BackendClient:
    def __init__(self, base_url: str, repository: Repository):
        self.repository = repository
        self.http = httpx.AsyncClient(base_url=base_url.rstrip("/"), timeout=httpx.Timeout(45, connect=10))
        self._refresh_lock = asyncio.Lock()

    def _tokens(self) -> dict[str, Any] | None:
        return self.repository.get_json("tokens")

    def authorized(self) -> bool:
        return self._tokens() is not None

    async def _exchange(self, request_id: str, secret: str) -> dict[str, Any]:
        response = await self.http.post(f"/api/v1/auth/registration-requests/{request_id}/exchange", json={"pollingSecret": secret})
        self._check(response)
        result = response.json()
        result["expiresAt"] = time.time() + int(result.get("expiresIn", 0))
        self.repository.set_json("tokens", result)
        self.repository.delete_many("registration_request")
        return result

    async def register(self, code: str, device_name: str, client_identifier: str, interval: float) -> None:
        response = await self.http.post("/api/v1/auth/registration-requests", json={
            "registrationCode": code, "deviceName": device_name, "deviceType": 2,
            "clientIdentifier": client_identifier,
        })
        self._check(response)
        request = response.json()
        self.repository.set_json("registration_request", request)
        request_id, secret = request["requestId"], request["pollingSecret"]
        while True:
            response = await self.http.get(f"/api/v1/auth/registration-requests/{request_id}", headers={"X-Polling-Secret": secret})
            self._check(response)
            status = int(response.json()["status"])
            if status == 2:
                await self._exchange(request_id, secret)
                return
            if status in (3, 4, 5):
                self.repository.delete_many("registration_request")
                names = {3: "rejected", 4: "expired", 5: "already completed"}
                raise BackendError(f"Registration {names[status]} (status {status})")
            if status != 1:
                raise BackendError(f"Unknown registration status: {status}")
            await asyncio.sleep(interval)

    async def resume_registration(self, interval: float) -> bool:
        request = self.repository.get_json("registration_request")
        if not request:
            return False
        request_id, secret = request["requestId"], request["pollingSecret"]
        while True:
            response = await self.http.get(f"/api/v1/auth/registration-requests/{request_id}", headers={"X-Polling-Secret": secret})
            self._check(response)
            status = int(response.json()["status"])
            if status == 2:
                await self._exchange(request_id, secret)
                return True
            if status in (3, 4, 5):
                self.repository.delete_many("registration_request")
                raise BackendError(f"Registration ended with status {status}")
            if status != 1:
                raise BackendError(f"Unknown registration status: {status}")
            await asyncio.sleep(interval)

    @staticmethod
    def _check(response: httpx.Response) -> None:
        if response.is_error:
            raise BackendError(f"Backend returned HTTP {response.status_code}: {response.text[:500]}")

    async def _refresh(self) -> None:
        async with self._refresh_lock:
            tokens = self._tokens()
            if not tokens:
                raise BackendError("Telegram device is not registered")
            if float(tokens.get("expiresAt", 0)) > time.time() + 30:
                return
            response = await self.http.post("/api/v1/auth/refresh", json={"refreshToken": tokens["refreshToken"]})
            self._check(response)
            renewed = response.json()
            renewed["expiresAt"] = time.time() + int(renewed.get("expiresIn", 0))
            self.repository.set_json("tokens", renewed)

    async def _request(self, method: str, path: str, *, retry_get: bool = True, **kwargs: Any) -> httpx.Response:
        await self._refresh()
        tokens = self._tokens()
        headers = dict(kwargs.pop("headers", {}))
        headers["Authorization"] = f"Bearer {tokens['accessToken']}"
        response = await self.http.request(method, path, headers=headers, **kwargs)
        if response.status_code == 401 and method == "GET" and retry_get:
            async with self._refresh_lock:
                tokens = self._tokens()
                renewed = await self.http.post("/api/v1/auth/refresh", json={"refreshToken": tokens["refreshToken"]})
                self._check(renewed)
                data = renewed.json()
                data["expiresAt"] = time.time() + int(data.get("expiresIn", 0))
                self.repository.set_json("tokens", data)
            return await self._request(method, path, retry_get=False, **kwargs)
        self._check(response)
        return response

    async def get_json(self, path: str) -> Any:
        return (await self._request("GET", path)).json()

    async def stream_message(self, conversation_id: str, text: str, approval_mode: str = "confirm") -> AsyncIterator[dict]:
        await self._refresh()
        tokens = self._tokens()
        async with self.http.stream(
            "POST", f"/api/v1/conversations/{conversation_id}/messages",
            headers={"Authorization": f"Bearer {tokens['accessToken']}", "Accept": "text/event-stream"},
            json={"userId": "owner", "text": text, "approvalMode": approval_mode},
        ) as response:
            if response.is_error:
                body = (await response.aread()).decode(errors="replace")
                raise BackendError(f"Backend returned HTTP {response.status_code}: {body[:500]}")
            async for event in events(response):
                yield event

    async def decide_approval(self, action_id: str, approved: bool) -> None:
        await self._request("POST", f"/api/v1/approvals/{action_id}/decision", json={"approved": approved})

    async def logout(self, all_devices: bool = False) -> None:
        tokens = self._tokens()
        if tokens:
            path = "/api/v1/auth/logout-all" if all_devices else "/api/v1/auth/logout"
            kwargs = {} if all_devices else {"json": {"refreshToken": tokens["refreshToken"]}}
            await self._request("POST", path, **kwargs)
        self.repository.delete_many("tokens")

    async def close(self) -> None:
        await self.http.aclose()
