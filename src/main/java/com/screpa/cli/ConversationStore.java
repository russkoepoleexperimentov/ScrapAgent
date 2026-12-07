package com.screpa.cli;

import com.fasterxml.jackson.databind.ObjectMapper;
import java.io.*;
import java.nio.file.Path;

/** Persists local UI history and stable conversation/user identifiers. */
public final class ConversationStore {
    private final LocalState state;
    private final Path path;
    private final ObjectMapper json;
    private LocalState.Conversation current;

    public ConversationStore(LocalState state, Path path, ObjectMapper json) {
        this.state = state;
        this.path = path;
        this.json = json;
    }
    public LocalState.Conversation select(String id) {
        current = state.select(id);
        save();
        return current;
    }
    public LocalState.Conversation current() { return current; }
    public String userId() { return state.userId; }
    public LocalState state() { return state; }
    public void save() {
        try { state.save(path, json); }
        catch (IOException e) { throw new UncheckedIOException(e); }
    }
}
