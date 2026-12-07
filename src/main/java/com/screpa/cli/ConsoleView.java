package com.screpa.cli;

import com.screpa.api.Transport;
import java.io.PrintStream;
import java.net.URI;

public final class ConsoleView {
    private final PrintStream out;
    private final boolean color;
    private final UiText text;
    private boolean answerOpen;

    public ConsoleView(PrintStream out, boolean color, UiText text) {
        this.out = out;
        this.color = color;
        this.text = text;
    }
    public void welcome(URI api, String transport, String userId, String conversationId) {
        line("");
        line(paint("36;1", text.get("brand")));
        line(text.format("welcome.transport", transport));
        line(text.format("welcome.api", api));
        line(text.format("welcome.user", userId));
        line(text.format("welcome.conversation", conversationId));
        line(text.get("welcome.commands"));
        line("");
    }
    public void prompt() { out.print(paint("36", text.get("prompt"))); out.flush(); }
    public void userLine(String value) { line(text.format("user.line", value)); }
    public void line(String value) { out.println(value); }
    public void clear() { if (color) out.print("\033[H\033[2J"); }
    public void answer(String value) {
        if (!answerOpen) { out.print(paint("36;1", text.get("assistant.prefix"))); answerOpen = true; }
        out.print(value);
        out.flush();
    }
    public void status(String value) {
        finishAnswer();
        line(paint("90", "  " + value));
    }
    public void finishAnswer() { if (answerOpen) { line(""); answerOpen = false; } }
    public void state(String value) { line(paint("90", text.format("task.state", value))); }
    public void help() { line(text.get("help")); }
    public void history(LocalState.Conversation conversation) {
        line("");
        line(text.format("history.title", conversation.id));
        conversation.history.forEach(m -> line(text.format("history.row", m.role(), m.text())));
        line("");
    }
    public void sessions(ConversationStore store) {
        line("");
        line(text.get("sessions.title"));
        store.state().conversations.values().forEach(c ->
                line(text.format("sessions.row", c == store.current() ? "* " : "  ", c.id, c.title)));
        line(text.get("sessions.hint"));
    }
    public void tasks(LocalState.Conversation conversation) {
        line("");
        line(text.format("tasks.title", conversation.id));
        conversation.tasks.forEach(t -> line(text.format("tasks.row", t.status, t.text)));
        line("");
    }
    public void usage(LocalState.Conversation conversation) {
        long input = 0, outputTokens = 0, unknownCost = 0;
        java.math.BigDecimal cost = java.math.BigDecimal.ZERO;
        for (var task : conversation.tasks) {
            input += task.inputTokens; outputTokens += task.outputTokens;
            if (task.cost != null) cost = cost.add(task.cost);
            else if (task.usageReceived) unknownCost++;
        }
        line("");
        line(text.format("usage.title", conversation.id));
        line(text.format("usage.tokens", conversation.tasks.size(), input, outputTokens));
        line(text.format("usage.cost", cost, unknownCost));
        line(text.format("usage.missing", conversation.tasks.stream().filter(t -> !t.usageReceived).count()));
        line("");
    }
    public void backendConversations(com.fasterxml.jackson.databind.JsonNode rows) {
        line("");
        line(text.get("sessions.title"));
        if (rows.isArray()) rows.forEach(c -> line(text.format("backend.conversation",
                c.path("conversationId").asText(), c.path("updatedAt").asText(),
                c.path("preview").asText())));
        line("");
    }
    public void backendHistory(com.fasterxml.jackson.databind.JsonNode response, LocalState.Conversation local) {
        line("");
        line(text.format("history.title", local.id));
        local.history.clear();
        var messages = response.path("messages");
        if (messages.isArray()) messages.forEach(m -> {
            String role = m.path("role").asText();
            String content = m.path("text").asText();
            local.history.add(new LocalState.Message(role, content));
            line(text.format("history.row", role, content));
        });
        line("");
    }
    public void notifications(com.fasterxml.jackson.databind.JsonNode notifications) {
        line("");
        line(text.get("notifications.title"));
        if (notifications.isArray()) notifications.forEach(n -> line(text.format("notifications.row",
                n.path("id").asText(), n.path("dueAt").asText(), n.path("text").asText(),
                n.path("acknowledgedAt").isNull() || n.path("acknowledgedAt").isMissingNode()
                        ? text.get("notifications.pending") : text.get("notifications.acknowledged"))));
        line("");
    }
    public void device(com.fasterxml.jackson.databind.JsonNode device) {
        line(text.format("device.info", device.path("id").asText(), device.path("name").asText(),
                device.path("type").asInt(), device.path("status").asInt()));
    }
    public String text(String key) { return text.get(key); }
    public String format(String key, Object... args) { return text.format(key, args); }
    private String paint(String code, String value) {
        return color ? "\033[" + code + "m" + value + "\033[0m" : value;
    }
}
