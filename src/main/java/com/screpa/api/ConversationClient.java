package com.screpa.api;

import com.fasterxml.jackson.databind.ObjectMapper;
import java.io.*;
import java.net.*;
import java.net.http.HttpRequest;
import java.nio.charset.StandardCharsets;
import java.time.Duration;
import java.util.*;
import java.util.function.Consumer;
import com.fasterxml.jackson.databind.JsonNode;

public final class ConversationClient {
    private final URI base;
    private final ObjectMapper json;
    private final Transport transport;

    public ConversationClient(URI base, ObjectMapper json, Transport transport) {
        if (!Set.of("http", "https").contains(base.getScheme()) || base.getHost() == null
                || base.getQuery() != null || base.getFragment() != null) {
            throw new IllegalArgumentException("API URL должен быть HTTP(S)-адресом без query и fragment");
        }
        this.base = URI.create(base.toString().replaceAll("/+$", "") + "/");
        this.json = json;
        this.transport = transport;
    }

    public void send(String conversationId, String userId, String text, Consumer<SseReader.Event> listener)
            throws IOException, InterruptedException {
        send(conversationId, userId, text, null, listener);
    }

    public void send(String conversationId, String text, String approvalMode, String accessToken, Consumer<SseReader.Event> listener)
            throws IOException, InterruptedException {
        if (conversationId.isBlank() || text.isBlank())
            throw new IllegalArgumentException("conversationId и text не могут быть пустыми");
        String id = URLEncoder.encode(conversationId, StandardCharsets.UTF_8).replace("+", "%20");
        var request = HttpRequest.newBuilder(base.resolve("api/v1/conversations/" + id + "/messages"))
                .timeout(Duration.ofSeconds(300))
                .header("Content-Type", "application/json")
                .header("Accept", "text/event-stream")
                .header("Authorization", "Bearer " + Objects.requireNonNullElse(accessToken, "fixture-token"))
                .POST(HttpRequest.BodyPublishers.ofString(
                        json.writeValueAsString(Map.of("text", text, "approvalMode", approvalMode)), StandardCharsets.UTF_8))
                .build();
        try (var response = transport.send(request)) {
            if (response.status() < 200 || response.status() >= 300) {
                String body = new String(response.body().readNBytes(2048), StandardCharsets.UTF_8);
                throw new IOException("HTTP " + response.status() + ": " + body);
            }
            if (!response.contentType().split(";", 2)[0].strip().equalsIgnoreCase("text/event-stream"))
                throw new IOException("Ожидался text/event-stream, получен " + response.contentType());
            new SseReader(json).read(response.body(), listener);
        }
    }

    public JsonNode get(String path, String token) throws IOException, InterruptedException {
        return request("GET", path, null, token, null).body();
    }
    public void postNoContent(String path, String token) throws IOException, InterruptedException {
        var builder = HttpRequest.newBuilder(base.resolve(path)).timeout(Duration.ofSeconds(30))
                .header("Accept", "application/json");
        if (token != null) builder.header("Authorization", "Bearer " + token);
        try (var response = transport.send(builder.POST(HttpRequest.BodyPublishers.noBody()).build())) {
            if (response.status() < 200 || response.status() >= 300)
                throw new IOException("HTTP " + response.status() + ": "
                        + new String(response.body().readNBytes(2048), StandardCharsets.UTF_8));
        }
    }
    public JsonNode get(String path, String token, String pollingSecretHeader)
            throws IOException, InterruptedException {
        var builder = HttpRequest.newBuilder(base.resolve(path)).timeout(Duration.ofSeconds(30))
                .header("Accept", "application/json");
        if (token != null) builder.header("Authorization", "Bearer " + token);
        if (pollingSecretHeader != null) builder.header("X-Polling-Secret", pollingSecretHeader);
        try (var response = transport.send(builder.GET().build())) {
            String content = new String(response.body().readAllBytes(), StandardCharsets.UTF_8);
            if (response.status() < 200 || response.status() >= 300)
                throw new IOException("HTTP " + response.status() + ": " + content);
            return content.isBlank() ? json.createObjectNode() : json.readTree(content);
        }
    }

    public JsonNode postJson(String path, Object payload, String token) throws IOException, InterruptedException {
        return request("POST", path, payload, token, null).body();
    }
    public void decideApproval(String actionId, boolean approved, String token)
            throws IOException, InterruptedException {
        String id = URLEncoder.encode(actionId, StandardCharsets.UTF_8).replace("+", "%20");
        postJson("api/v1/approvals/" + id + "/decision", Map.of("approved", approved), token);
    }

    private ApiResponse request(String method, String path, Object payload, String token, String accept)
            throws IOException, InterruptedException {
        var builder = HttpRequest.newBuilder(base.resolve(path))
                .timeout(Duration.ofSeconds(30))
                .header("Accept", Objects.requireNonNullElse(accept, "application/json"));
        if (token != null && !token.isBlank()) builder.header("Authorization", "Bearer " + token);
        if (payload != null) builder.header("Content-Type", "application/json");
        HttpRequest request = payload == null
                ? builder.method(method, HttpRequest.BodyPublishers.noBody()).build()
                : builder.method(method, HttpRequest.BodyPublishers.ofString(json.writeValueAsString(payload))).build();
        try (var response = transport.send(request)) {
            String content = new String(response.body().readAllBytes(), StandardCharsets.UTF_8);
            if (response.status() < 200 || response.status() >= 300)
                throw new IOException("HTTP " + response.status() + ": " + content);
            return new ApiResponse(response.status(), content.isBlank() ? json.createObjectNode() : json.readTree(content));
        }
    }
    public record ApiResponse(int status, JsonNode body) {}
}
