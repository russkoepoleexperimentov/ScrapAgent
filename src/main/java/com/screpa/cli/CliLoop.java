package com.screpa.cli;

import java.io.*;
import java.nio.charset.StandardCharsets;

public final class CliLoop {
    private final ConsoleView view;
    private final AgentTurn turn;
    private final CommandRegistry commands;
    private boolean running = true;
    private final BufferedReader reader;

    public CliLoop(ConsoleView view, AgentTurn turn, CommandRegistry commands, UiText text, BufferedReader reader) {
        this.view = view; this.turn = turn; this.commands = commands; this.reader = reader;
    }
    public void run() throws IOException {
        // Console.reader() may use the legacy Windows console charset even when
        // the terminal and Gradle launcher are configured for UTF-8.
        while (running) {
            view.prompt();
            String input = reader.readLine();
            if (input == null) break;
            accept(input.strip());
        }
    }
    public void accept(String input) {
        if (input.isBlank()) return;
        if (!input.startsWith("/")) { turn.send(input); return; }
        String[] parts = input.split("\\s+", 2);
        String argument = parts.length == 2 ? parts[1].strip() : "";
        if (parts[0].equals("/exit") || parts[0].equals("/quit")) running = false;
        commands.execute(parts[0], argument);
    }
}
