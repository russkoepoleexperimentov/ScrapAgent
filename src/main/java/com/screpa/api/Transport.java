package com.screpa.api;

import java.io.IOException;
import java.io.InputStream;
import java.net.http.HttpRequest;

/** Only this boundary knows whether a response comes from HTTP or a fixture. */
@FunctionalInterface
public interface Transport {
    Response send(HttpRequest request) throws IOException, InterruptedException;

    record Response(int status, String contentType, InputStream body) implements AutoCloseable {
        @Override public void close() throws IOException { body.close(); }
    }
}
