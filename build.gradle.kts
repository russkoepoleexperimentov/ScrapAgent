import java.io.OutputStream

plugins {
    id("java")
    id("application")
}

group = "com.screpa"
version = "0.1.0"

repositories { mavenCentral() }

java { toolchain { languageVersion = JavaLanguageVersion.of(21) } }

application { mainClass = "com.example.Main" }

tasks.withType<JavaCompile>().configureEach { options.encoding = "UTF-8" }

tasks.named<JavaExec>("run") {
    standardInput = System.`in`
    systemProperty("file.encoding", "UTF-8")
    systemProperty("stdout.encoding", "UTF-8")
    systemProperty("stderr.encoding", "UTF-8")
    systemProperty("stdin.encoding", "UTF-8")
    jvmArgs("-Dfile.encoding=UTF-8", "-Dstdin.encoding=UTF-8",
        "-Dstdout.encoding=UTF-8", "-Dstderr.encoding=UTF-8")
}

if (System.getProperty("os.name").startsWith("Windows", ignoreCase = true)) {
    val setWindowsConsoleUtf8 = tasks.register<Exec>("setWindowsConsoleUtf8") {
        commandLine("cmd", "/c", "chcp 65001")
        standardOutput = OutputStream.nullOutputStream()
        errorOutput = OutputStream.nullOutputStream()
    }
    tasks.named("run") { dependsOn(setWindowsConsoleUtf8) }
}

dependencies {
    implementation("com.fasterxml.jackson.core:jackson-databind:2.18.3")
    testImplementation(platform("org.junit:junit-bom:6.0.0"))
    testImplementation("org.junit.jupiter:junit-jupiter")
    testRuntimeOnly("org.junit.platform:junit-platform-launcher")
}

tasks.test { useJUnitPlatform() }

tasks.register<Exec>("packageWindows") {
    dependsOn(tasks.installDist)
    val outputDir = layout.buildDirectory.dir("jpackage").get().asFile
    val inputDir = layout.buildDirectory.dir("install/ScrepaAgent/lib").get().asFile
    doFirst {
        outputDir.mkdirs()
        commandLine(
            "jpackage",
            "--type", "app-image",
            "--name", "ScrepaAgent",
            "--app-version", project.version.toString(),
            "--vendor", "ScrepaAgent",
            "--input", inputDir.absolutePath,
            "--main-jar", "ScrepaAgent-${project.version}.jar",
            "--main-class", "com.example.Main",
            "--dest", outputDir.absolutePath,
            "--win-console"
        )
    }
}
