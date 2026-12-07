package com.screpa.api;

import com.fasterxml.jackson.databind.*;
import com.fasterxml.jackson.databind.node.ObjectNode;
import java.io.*;
import java.net.http.HttpRequest;
import java.nio.charset.StandardCharsets;

/** Converts predefined JSON into the same SSE bytes returned by the server. */
public final class FixtureTransport implements Transport {
    private final ObjectMapper json;
    private final String resource;

    public FixtureTransport(ObjectMapper json, String resource) {
        this.json = json;
        this.resource = resource;
    }

    @Override
    public Response send(HttpRequest request) throws IOException {
        try (InputStream source = FixtureTransport.class.getResourceAsStream(resource)) {
            if (source == null) throw new IOException("Fixture not found: " + resource);
            JsonNode fixture = json.readTree(source);
            StringBuilder wire = new StringBuilder();
            String path = request.uri().getPath();
            String conversationId = path.substring(path.lastIndexOf("/conversations/") + 15);
            conversationId = conversationId.substring(0, conversationId.lastIndexOf("/messages"));
            for (JsonNode event : fixture.path("events")) {
                ObjectNode data = ((ObjectNode) event.path("data")).deepCopy();
                if (event.path("event").asText().equals("turn.completed")) {
                    data.put("conversationId", conversationId);
                }
                wire.append("event: ").append(event.path("event").asText()).append("\n")
                        .append("data: ").append(json.writeValueAsString(data)).append("\n\n");
            }
            return new Response(fixture.path("httpStatus").asInt(200), "text/event-stream; charset=utf-8",
                    new ByteArrayInputStream(wire.toString().getBytes(StandardCharsets.UTF_8)));
        }
    }
}
