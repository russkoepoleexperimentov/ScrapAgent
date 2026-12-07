package com.screpa.api;

import com.fasterxml.jackson.databind.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.function.Consumer;

public final class SseReader {
    public record Event(String name, JsonNode data) {}
    private final ObjectMapper json;

    public SseReader(ObjectMapper json) { this.json = json; }

    /** Reads only until a terminal event; an EOF without one is an interrupted turn. */
    public void read(InputStream stream, Consumer<Event> listener) throws IOException {
        var reader = new BufferedReader(new InputStreamReader(stream, StandardCharsets.UTF_8));
        String event = "message";
        StringBuilder data = new StringBuilder();
        boolean firstLine = true;
        for (String line; (line = reader.readLine()) != null;) {
            if (firstLine && line.startsWith("\uFEFF")) line = line.substring(1);
            firstLine = false;
            if (line.isEmpty()) {
                if (!data.isEmpty()) {
                    JsonNode payload = json.readTree(data.toString());
                    if (payload == null || !payload.isObject()) throw new IOException("SSE data must be a JSON object");
                    listener.accept(new Event(event, payload));
                    if (event.equals("turn.completed") || event.equals("error")) return;
                }
                event = "message";
                data.setLength(0);
                continue;
            }
            if (line.startsWith(":")) continue;
            int colon = line.indexOf(':');
            String field = colon < 0 ? line : line.substring(0, colon);
            String value = colon < 0 ? "" : line.substring(colon + 1);
            if (value.startsWith(" ")) value = value.substring(1);
            switch (field) {
                case "event" -> event = value;
                case "data" -> {
                    if (!data.isEmpty()) data.append('\n');
                    data.append(value);
                }
                default -> { /* SSE id/retry and unknown fields do not affect this POST stream. */ }
            }
        }
        throw new EOFException("Поток оборвался до turn.completed или error. Диалог сохранён; сообщение не отправлено повторно.");
    }
}
