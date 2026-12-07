package com.screpa.api;

import com.fasterxml.jackson.databind.JsonNode;
import java.io.IOException;
import java.net.URLEncoder;
import java.nio.charset.StandardCharsets;

/** Owner scoped conversations and notification endpoints. */
public final class OwnerApi {
    private final ConversationClient http;
    public OwnerApi(ConversationClient http) { this.http = http; }
    public JsonNode conversations(String token) throws IOException, InterruptedException {
        return http.get("api/v1/conversations", token);
    }
    public JsonNode history(String conversationId, String token) throws IOException, InterruptedException {
        return http.get("api/v1/conversations/" + enc(conversationId), token);
    }
    public JsonNode notifications(String token) throws IOException, InterruptedException {
        return http.get("api/v1/notifications", token);
    }
    public void acknowledge(String id, String token) throws IOException, InterruptedException {
        http.postNoContent("api/v1/notifications/" + enc(id) + "/ack", token);
    }
    private static String enc(String value) {
        return URLEncoder.encode(value, StandardCharsets.UTF_8).replace("+", "%20");
    }
}
