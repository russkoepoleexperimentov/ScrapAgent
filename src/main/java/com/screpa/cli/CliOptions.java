package com.screpa.cli;

import java.net.URI;
import java.nio.file.Path;
import java.util.*;
import java.util.function.Consumer;

public final class CliOptions {
    public URI api;
    private String apiOverride;
    public String userId, conversation, fixture = "success", deviceName = "Java CLI", approvalMode = "confirm";
    public Path statePath = Path.of(".screpa", "state.json");
    public boolean noColor, demo, help, mock;

    public static CliOptions parse(String[] args) {
        CliOptions options = new CliOptions();
        Map<String, Consumer<String>> values = Map.of(
                "--api-url", s -> options.apiOverride = nonblank(s),
                "--user-id", s -> options.userId = nonblank(s),
                "--conversation", s -> options.conversation = nonblank(s),
                "--state", s -> options.statePath = Path.of(nonblank(s)),
                "--device-name", s -> options.deviceName = nonblank(s),
                "--approval-mode", s -> {
                    if (!Set.of("auto", "confirm").contains(s)) throw new IllegalArgumentException("--approval-mode must be auto or confirm");
                    options.approvalMode = s;
                },
                "--fixture", s -> {
                    if (!Set.of("success", "error", "tool-failure", "disconnect").contains(s))
                        throw new IllegalArgumentException("Unknown fixture: " + s);
                    options.fixture = s;
                });
        Map<String, Runnable> flags = Map.of(
                "--no-color", () -> options.noColor = true,
                "--mock", () -> options.mock = true,
                "--demo", () -> options.demo = true,
                "--help", () -> options.help = true,
                "-h", () -> options.help = true);
        for (int i = 0; i < args.length; i++) {
            Runnable flag = flags.get(args[i]);
            if (flag != null) { flag.run(); continue; }
            Consumer<String> value = values.get(args[i]);
            if (value == null) throw new IllegalArgumentException("Unknown option: " + args[i]);
            if (++i == args.length) throw new IllegalArgumentException("Missing value for " + args[i - 1]);
            value.accept(args[i]);
        }
        try {
            options.api = AppConfig.apiBase(options.apiOverride, System.getenv("SCREPA_API_URL"));
        } catch (java.io.IOException e) {
            throw new IllegalStateException("Cannot load screpa.properties", e);
        }
        return options;
    }
    private static String nonblank(String value) {
        if (value.isBlank()) throw new IllegalArgumentException("Option value must not be blank");
        return value;
    }
}
