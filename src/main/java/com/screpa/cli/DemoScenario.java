package com.screpa.cli;

import com.fasterxml.jackson.databind.ObjectMapper;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.*;

public final class DemoScenario {
    private DemoScenario() {}
    public static List<String> messages() {
        try (InputStream input = DemoScenario.class.getResourceAsStream("/demo/scenario.json")) {
            if (input == null) throw new IllegalStateException("Missing demo scenario");
            return new ObjectMapper().readTree(input).path("messages").findValuesAsText("");
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
    }
}
