package com.screpa.cli;

import com.fasterxml.jackson.databind.ObjectMapper;
import com.screpa.api.*;

import java.io.*;
import java.net.URI;
import java.nio.charset.StandardCharsets;
import java.nio.file.Path;
import java.util.*;
import java.util.function.Consumer;

public final class Cli {
    public void run(String[] args) throws IOException {
        CliOptions options = CliOptions.parse(args);
        UiText text = UiText.russian();
        ConsoleView view = new ConsoleView(System.out,
                System.console() != null && System.getenv("NO_COLOR") == null && !options.noColor, text);
        if (options.help) {
            view.help();
            return;
        }
        ObjectMapper json = new ObjectMapper();
        LocalState state = LocalState.load(options.statePath, json);
        if (options.userId != null) {
            if (!state.conversations.isEmpty() && !state.userId.equals(options.userId))
                throw new IllegalArgumentException(text.format("user.id.conflict"));
            state.userId = options.userId;
        }
        String conversationId = Objects.requireNonNullElseGet(options.conversation,
                () -> Objects.requireNonNullElseGet(state.activeConversation, () -> UUID.randomUUID().toString()));
        ConversationStore store = new ConversationStore(state, options.statePath, json);
        LocalState.Conversation conversation = store.select(conversationId);

        // Единственная точка переключения моков и сети.
        Transport transport = options.mock
                ? new FixtureTransport(json, "/mock/" + options.fixture + ".json")
                : new HttpTransport();
        ConversationClient client = new ConversationClient(options.api, json, transport);
        TokenManager tokens = new TokenManager(state, store, new DeviceAuthClient(client), json);
        OwnerApi ownerApi = new OwnerApi(client);
        view.welcome(options.api, transport.getClass().getSimpleName(), state.userId, conversation.id);

        BufferedReader input = new BufferedReader(new InputStreamReader(System.in, StandardCharsets.UTF_8));
        AgentTurn turn = new AgentTurn(client, store, view, text, tokens, options.approvalMode, input);
        CommandRegistry commands = new CommandRegistry(store, view, text, () -> conversationRef(store), tokens, ownerApi);
        CliLoop loop = new CliLoop(view, turn, commands, text, input);
        if (options.demo) {
            for (String line : DemoScenario.messages()) {
                view.userLine(line);
                loop.accept(line);
            }
        } else {
            loop.run();
        }
    }

    private LocalState.Conversation conversationRef(ConversationStore store) {
        return store.current();
    }
}
