package com.screpa.cli;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import com.screpa.api.DeviceAuthClient;
import java.io.IOException;

/** Keeps access tokens current; refresh tokens remain in the local state file. */
public final class TokenManager {
    private final LocalState state;
    private final ConversationStore store;
    private final DeviceAuthClient auth;

    public TokenManager(LocalState state, ConversationStore store, DeviceAuthClient auth, ObjectMapper json) {
        this.state = state; this.store = store; this.auth = auth;
    }
    public String accessToken() throws IOException, InterruptedException {
        if (state.refreshToken == null || state.refreshToken.isBlank())
            throw new IOException("Устройство не зарегистрировано. Используй /register <код>");
        if (state.accessToken == null || System.currentTimeMillis() >= state.tokenExpiresAt - 30_000) {
            JsonNode tokens = auth.refresh(state.refreshToken);
            state.accessToken = required(tokens, "accessToken");
            state.refreshToken = required(tokens, "refreshToken");
            state.tokenExpiresAt = System.currentTimeMillis() + tokens.path("expiresIn").asLong() * 1000;
            store.save();
        }
        return state.accessToken;
    }
    public void register(String code, String deviceName, String clientId) throws IOException, InterruptedException {
        JsonNode request = auth.register(code, deviceName, clientId);
        String requestId = required(request, "requestId");
        String secret = required(request, "pollingSecret");
        long expiresAt = request.path("expiresAt").asLong(System.currentTimeMillis() / 1000 + 600);
        while (System.currentTimeMillis() / 1000 < expiresAt) {
            JsonNode status = auth.poll(requestId, secret);
            int value = status.path("status").asInt();
            if (value == 2) {
                JsonNode tokens = auth.exchange(requestId, secret);
                state.accessToken = required(tokens, "accessToken");
                state.refreshToken = required(tokens, "refreshToken");
                state.tokenExpiresAt = System.currentTimeMillis() + tokens.path("expiresIn").asLong() * 1000;
                store.save();
                return;
            }
            if (value == 3 || value == 4) throw new IOException("Заявка отклонена или истекла.");
            try { Thread.sleep(2000); }
            catch (InterruptedException e) { Thread.currentThread().interrupt(); throw e; }
        }
        throw new IOException("Истёк срок ожидания подтверждения устройства.");
    }
    public void logout() throws IOException, InterruptedException {
        String token = accessToken();
        auth.logout(token, state.refreshToken);
        state.accessToken = null; state.refreshToken = null; state.tokenExpiresAt = 0;
        store.save();
    }
    public void logoutAll() throws IOException, InterruptedException {
        auth.logoutAll(accessToken());
        state.accessToken = null; state.refreshToken = null; state.tokenExpiresAt = 0;
        store.save();
    }
    public JsonNode device() throws IOException, InterruptedException {
        return auth.me(accessToken());
    }
    private static String required(JsonNode node, String name) throws IOException {
        String value = node.path(name).asText();
        if (value.isBlank()) throw new IOException("Ответ API не содержит " + name);
        return value;
    }
}
