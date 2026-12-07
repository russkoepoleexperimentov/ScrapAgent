package com.screpa.cli;

import java.io.*;
import java.net.URI;
import java.nio.file.*;
import java.util.Properties;

/** External settings beside the packaged executable, overridable by CLI/env. */
public final class AppConfig {
    private AppConfig() {}
    public static URI apiBase(String commandLine, String environment) throws IOException {
        if (commandLine != null && !commandLine.isBlank()) return URI.create(commandLine);
        if (environment != null && !environment.isBlank()) return URI.create(environment);
        Path file = configPath();
        Properties properties = new Properties();
        if (Files.exists(file)) {
            try (Reader reader = Files.newBufferedReader(file)) { properties.load(reader); }
        } else {
            Files.createDirectories(file.toAbsolutePath().getParent());
            properties.setProperty("api.baseUrl", "http://localhost:5000");
            try (Writer writer = Files.newBufferedWriter(file)) {
                properties.store(writer, "ScrepaAgent CLI settings");
            }
        }
        return URI.create(properties.getProperty("api.baseUrl", "http://localhost:5000").strip());
    }
    public static Path configPath() {
        String packagedPath = System.getProperty("jpackage.app-path");
        if (packagedPath != null && !packagedPath.isBlank())
            return Path.of(packagedPath).toAbsolutePath().getParent().resolve("screpa.properties");
        return Path.of("screpa.properties").toAbsolutePath();
    }
}
