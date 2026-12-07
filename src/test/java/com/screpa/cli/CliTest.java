package com.screpa.cli;

import com.fasterxml.jackson.databind.ObjectMapper;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.Path;
import static org.junit.jupiter.api.Assertions.*;

class CliTest {
    @TempDir Path directory;
    private final ObjectMapper json = new ObjectMapper();

    private String run(String fixture, String input, Path state) throws Exception {
        InputStream oldIn = System.in;
        PrintStream oldOut = System.out;
        var output = new ByteArrayOutputStream();
        try {
            System.setIn(new ByteArrayInputStream(input.getBytes(StandardCharsets.UTF_8)));
            System.setOut(new PrintStream(output, true, StandardCharsets.UTF_8));
            new Cli().run(new String[]{"--fixture", fixture, "--state", state.toString(),
                    "--conversation", "demo", "--user-id", "student-123", "--no-color"});
            return output.toString(StandardCharsets.UTF_8);
        } finally {
            System.setIn(oldIn);
            System.setOut(oldOut);
        }
    }

    @Test void fullPipelinePreservesIdentityAndHistoryAcrossRestarts() throws Exception {
        Path path = directory.resolve("state.json");
        String output = run("success", "Привет\n/exit\n", path);
        assertTrue(output.contains("Привет! Я Screpa."));
        assertTrue(output.contains("[completed]"));
        run("success", "Продолжим\n/exit\n", path);
        LocalState state = LocalState.load(path, json);
        assertEquals("student-123", state.userId);
        assertEquals("demo", state.activeConversation);
        assertEquals(4, state.conversations.get("demo").history.size());
        assertEquals(2, state.conversations.get("demo").tasks.size());
        assertEquals(840, state.conversations.get("demo").tasks.stream().mapToLong(t -> t.inputTokens).sum());
    }

    @Test void serverErrorIsNotReportedAsCompletedAndCliAcceptsNextCommand() throws Exception {
        Path path = directory.resolve("error.json");
        String output = run("error", "Привет\n/tasks\n/exit\n", path);
        assertTrue(output.contains("llm_gateway_error"));
        assertFalse(output.contains("[completed]"));
        assertEquals("error", LocalState.load(path, json).conversations.get("demo").tasks.getFirst().status);
    }

    @Test void disconnectPreservesPartialAnswerAndToolFailureCanStillCompleteTurn() throws Exception {
        Path path = directory.resolve("disconnect.json");
        run("disconnect", "Привет\n/exit\n", path);
        var conversation = LocalState.load(path, json).conversations.get("demo");
        assertEquals("interrupted", conversation.tasks.getFirst().status);
        assertTrue(conversation.history.getLast().text().contains("Частичный ответ"));
        String output = run("tool-failure", "Привет\n/usage\n/exit\n", directory.resolve("tool.json"));
        assertTrue(output.contains("FAIL list_workspace"));
        assertTrue(output.contains("[completed]"));
        assertTrue(output.contains("без стоимости: 1"));
    }
}
