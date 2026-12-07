package com.screpa.cli;

import com.fasterxml.jackson.databind.JsonNode;
import com.screpa.api.*;
import java.io.IOException;
import java.util.*;
import java.util.function.Consumer;

public final class AgentTurn {
    private final ConversationClient client;
    private final ConversationStore store;
    private final ConsoleView view;
    private final UiText text;
    private final TokenManager tokens;

    public AgentTurn(ConversationClient client, ConversationStore store, ConsoleView view, UiText text, TokenManager tokens) {
        this.client = client; this.store = store; this.view = view; this.text = text; this.tokens = tokens;
    }
    public void send(String message) {
        var conversation = store.current();
        if (conversation.history.isEmpty())
            conversation.title = message.substring(0, Math.min(48, message.length()));
        conversation.history.add(new LocalState.Message("you", message));
        var task = new LocalState.Task(message);
        conversation.tasks.add(task);
        store.save();
        StringBuilder answer = new StringBuilder();
        Map<String, Consumer<JsonNode>> handlers = new HashMap<>();
        handlers.put("message.delta", data -> {
            String delta = data.path("text").asText("");
            view.answer(delta);
            answer.append(delta);
        });
        handlers.put("tool.started", data -> view.status(text.format("event.tool.started",
                data.path("name").asText(), data.path("displayName").asText())));
        handlers.put("tool.completed", data -> view.status(text.format(
                data.path("success").asBoolean() ? "event.tool.success" : "event.tool.failure",
                data.path("name").asText())));
        handlers.put("usage", data -> {
            task.usageReceived = true;
            task.model = data.path("model").asText();
            task.inputTokens = data.path("inputTokens").asLong();
            task.outputTokens = data.path("outputTokens").asLong();
            task.cost = data.path("cost").isNumber() ? data.path("cost").decimalValue() : null;
            view.status(text.format("event.usage", task.model, task.inputTokens, task.outputTokens,
                    Objects.toString(task.cost, text.get("usage.unknown"))));
        });
        handlers.put("error", data -> {
            task.status = "error";
            view.status(text.format("event.error", data.path("code").asText(), data.path("message").asText()));
        });
        handlers.put("turn.completed", data -> {
            if (!conversation.id.equals(data.path("conversationId").asText()))
                throw new IllegalStateException(text.get("event.conversation.mismatch"));
            task.status = "completed";
        });
        view.line("");
        try {
            client.send(conversation.id, store.userId(), message, tokens.accessToken(),
                    event -> handlers.getOrDefault(event.name(), ignored -> {}).accept(event.data()));
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            task.status = "interrupted";
            view.status(text.get("request.interrupted"));
        } catch (IOException | RuntimeException e) {
            task.status = "interrupted";
            view.status(text.format("request.failed", e.getMessage()));
            view.status(text.format("request.saved", conversation.id));
        } finally {
            view.finishAnswer();
            if (!answer.isEmpty()) conversation.history.add(new LocalState.Message("screpa", answer.toString()));
            store.save();
            view.state(task.status);
            view.line("");
        }
    }
}
