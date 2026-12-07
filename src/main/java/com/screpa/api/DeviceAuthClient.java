package com.screpa.api;

import com.fasterxml.jackson.databind.JsonNode;
import java.io.IOException;
import java.net.URLEncoder;
import java.nio.charset.StandardCharsets;
import java.util.Map;

/** Device registration, approval polling, token exchange and refresh. */
public final class DeviceAuthClient {
    private final ConversationClient api;
    public DeviceAuthClient(ConversationClient api) { this.api = api; }

    public JsonNode register(String code, String name, String clientId) throws IOException, InterruptedException {
        return api.postJson("api/v1/auth/registration-requests",
                Map.of("registrationCode", code, "deviceName", name, "deviceType", 1,
                        "clientIdentifier", clientId), null);
    }
    public JsonNode poll(String requestId, String secret) throws IOException, InterruptedException {
        return api.get("api/v1/auth/registration-requests/" + enc(requestId), null, secret);
    }
    public JsonNode exchange(String requestId, String secret) throws IOException, InterruptedException {
        return api.postJson("api/v1/auth/registration-requests/" + enc(requestId) + "/exchange",
                Map.of("pollingSecret", secret), null);
    }
    public JsonNode refresh(String refreshToken) throws IOException, InterruptedException {
        return api.postJson("api/v1/auth/refresh", Map.of("refreshToken", refreshToken), null);
    }
    public void logout(String accessToken, String refreshToken) throws IOException, InterruptedException {
        api.postJson("api/v1/auth/logout", Map.of("refreshToken", refreshToken), accessToken);
    }
    public JsonNode me(String accessToken) throws IOException, InterruptedException {
        return api.get("api/v1/devices/me", accessToken);
    }
    public void logoutAll(String accessToken) throws IOException, InterruptedException {
        api.postNoContent("api/v1/auth/logout-all", accessToken);
    }
    private static String enc(String value) {
        return URLEncoder.encode(value, StandardCharsets.UTF_8).replace("+", "%20");
    }
}
