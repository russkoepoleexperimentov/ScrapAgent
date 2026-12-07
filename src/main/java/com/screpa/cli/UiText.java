package com.screpa.cli;

import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.*;

public final class UiText {
    private final Properties values;
    private UiText(Properties values) { this.values = values; }

    public static UiText russian() {
        Properties properties = new Properties();
        try (InputStream stream = UiText.class.getResourceAsStream("/i18n/messages_ru.properties")) {
            if (stream == null) throw new IllegalStateException("Missing Russian UI text resource");
            properties.load(new InputStreamReader(stream, StandardCharsets.UTF_8));
            return new UiText(properties);
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
    }
    public String get(String key) {
        String value = values.getProperty(key);
        if (value == null) throw new IllegalArgumentException("Missing UI text key: " + key);
        return value;
    }
    public String format(String key, Object... args) {
        return String.format(Locale.ROOT, get(key), args);
    }
    public String help() {
        try (InputStream stream = UiText.class.getResourceAsStream("/i18n/help_ru.txt")) {
            if (stream == null) throw new IllegalStateException("Missing Russian help resource");
            return new String(stream.readAllBytes(), StandardCharsets.UTF_8);
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
    }
}
