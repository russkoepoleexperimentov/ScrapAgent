package com.screpa.cli;

import java.util.*;
import java.util.function.Consumer;

public final class CommandRegistry {
    private final Map<String, Consumer<String>> commands = new LinkedHashMap<>();
    private final ConversationStore store;
    private final ConsoleView view;
    private final UiText text;
    private final TokenManager tokens;
    private final com.screpa.api.OwnerApi ownerApi;

    public CommandRegistry(ConversationStore store, ConsoleView view, UiText text,
                           java.util.function.Supplier<LocalState.Conversation> current,
                           TokenManager tokens, com.screpa.api.OwnerApi ownerApi) {
        this.store = store; this.view = view; this.text = text;
        this.tokens = tokens; this.ownerApi = ownerApi;
        commands.put("/help", ignored -> view.help());
        commands.put("/new", ignored -> select(UUID.randomUUID().toString()));
        commands.put("/session", id -> {
            if (id.isBlank()) view.line(text.get("command.session.usage"));
            else select(id);
        });
        commands.put("/sessions", ignored -> api(() -> {
            var rows = ownerApi.conversations(tokens.accessToken());
            view.backendConversations(rows);
        }));
        commands.put("/history", ignored -> api(() -> view.backendHistory(
                ownerApi.history(current.get().id, tokens.accessToken()), current.get())));
        commands.put("/register", code -> api(() -> {
            if (code.isBlank()) {
                view.line(text.get("command.register.usage"));
                return;
            }
            tokens.register(code, "Java CLI", UUID.randomUUID().toString());
            view.line(text.get("auth.registered"));
        }));
        commands.put("/logout", ignored -> api(() -> { tokens.logout(); view.line(text.get("auth.logged.out")); }));
        commands.put("/logout-all", ignored -> api(() -> {
            tokens.logoutAll(); view.line(text.get("auth.logged.out"));
        }));
        commands.put("/notifications", ignored -> api(() -> view.notifications(ownerApi.notifications(tokens.accessToken()))));
        commands.put("/ack", id -> api(() -> {
            if (id.isBlank()) throw new IllegalArgumentException(text.get("notification.ack.usage"));
            ownerApi.acknowledge(id, tokens.accessToken());
            view.line(text.format("notification.acknowledged", id));
        }));
        commands.put("/device", ignored -> api(() -> view.device(tokens.device())));
        commands.put("/tasks", ignored -> view.tasks(current.get()));
        commands.put("/usage", ignored -> view.usage(current.get()));
        commands.put("/memory", ignored -> view.line(text.format("command.memory",
                current.get().history.size())));
        commands.put("/skills", ignored -> view.line(text.get("command.skills")));
        commands.put("/mcp", ignored -> view.line(text.get("command.mcp")));
        commands.put("/compact", ignored -> view.line(text.get("command.compact")));
        commands.put("/clear", ignored -> { view.clear(); view.line(text.format("command.clear", current.get().id)); });
        commands.put("/exit", ignored -> view.line(text.get("command.exit")));
        commands.put("/quit", commands.get("/exit"));
    }
    public void execute(String name, String argument) {
        commands.getOrDefault(name, ignored -> view.line(text.get("command.unknown"))).accept(argument);
    }
    private void select(String id) {
        var conversation = store.select(id);
        view.line(text.format("command.selected", conversation.id));
    }
    private void api(Checked action) {
        try { action.run(); }
        catch (Exception e) { view.line(text.format("api.error", e.getMessage())); }
    }
    @FunctionalInterface private interface Checked { void run() throws Exception; }
}
