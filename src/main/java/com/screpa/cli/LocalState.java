package com.screpa.cli;

import com.fasterxml.jackson.databind.ObjectMapper;
import java.io.IOException;
import java.nio.file.*;
import java.util.*;

/** Local UI state only; authoritative conversation history belongs to the backend. */
public final class LocalState {
    public String userId = UUID.randomUUID().toString();
    public String accessToken;
    public String refreshToken;
    public long tokenExpiresAt;
    public String deviceId;
    public String activeConversation;
    public Map<String, Conversation> conversations = new LinkedHashMap<>();

    public static final class Conversation {
        public String id;
        public String title = "Новый диалог";
        public List<Message> history = new ArrayList<>();
        public List<Task> tasks = new ArrayList<>();
        public Conversation() {}
        public Conversation(String id) { this.id = id; }
    }

    public record Message(String role, String text) {}
    public static final class Task {
        public String text;
        public String status = "running";
        public String model;
        public long inputTokens;
        public long outputTokens;
        public java.math.BigDecimal cost;
        public boolean usageReceived;
        public Task() {}
        public Task(String text) { this.text = text; }
    }

    public Conversation select(String id) {
        activeConversation = id;
        return conversations.computeIfAbsent(id, Conversation::new);
    }

    public static LocalState load(Path path, ObjectMapper json) throws IOException {
        if (!Files.exists(path)) return new LocalState();
        LocalState state = json.readValue(path.toFile(), LocalState.class);
        if (state == null || state.userId == null || state.userId.isBlank() || state.conversations == null)
            throw new IOException("Повреждён файл состояния: " + path);
        if (state.conversations == null) state.conversations = new LinkedHashMap<>();
        state.conversations.values().forEach(c -> c.tasks.stream()
                .filter(t -> t.status.equals("running")).forEach(t -> t.status = "interrupted"));
        return state;
    }

    public void save(Path path, ObjectMapper json) throws IOException {
        Path target = path.toAbsolutePath();
        Files.createDirectories(target.getParent());
        Path temporary = Files.createTempFile(target.getParent(), "state-", ".tmp");
        try {
            json.writerWithDefaultPrettyPrinter().writeValue(temporary.toFile(), this);
            try {
                Files.move(temporary, target, StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
            } catch (AtomicMoveNotSupportedException e) {
                Files.move(temporary, target, StandardCopyOption.REPLACE_EXISTING);
            }
        } finally {
            Files.deleteIfExists(temporary);
        }
    }
}
