package com.dev.dockcore.sdui

import com.dev.dockcore.sdui.infrastructure.CyrillicCodeScanner
import com.dev.dockcore.sdui.infrastructure.RepositoryPaths
import java.io.File
import org.junit.Assert.assertTrue
import org.junit.Test

class CodeLanguageTests {
    private val excludedDirectories: Set<String> = setOf("build", ".gradle", ".idea", ".kotlin")

    @Test
    fun allKotlinFiles_shouldNotContainCyrillicInCodeTokens() {
        val repositoryRoot: File = RepositoryPaths.root
        val sourceFiles: List<File> = RepositoryPaths.androidDirectory
            .walkTopDown()
            .onEnter { directory: File -> directory.name !in excludedDirectories }
            .filter { file: File -> file.isFile && file.extension == "kt" }
            .sortedBy { file: File -> file.path }
            .toList()
        assertTrue(
            "Expected at least one Kotlin source file under ${repositoryRoot.absolutePath}.",
            sourceFiles.isNotEmpty(),
        )

        val violations: MutableList<String> = mutableListOf()
        for (file: File in sourceFiles) {
            val sourceText: String = file.readText(charset = Charsets.UTF_8)
            val relativePath: String = file.relativeTo(base = repositoryRoot).path.replace(
                oldChar = '\\',
                newChar = '/',
            )
            val fileViolations: List<String> = CyrillicCodeScanner.findViolations(
                sourceText = sourceText,
                filePath = relativePath,
            )
            violations.addAll(elements = fileViolations)
        }

        val failureDetails: String = violations.joinToString(separator = "\n")
        assertTrue(failureDetails, violations.isEmpty())
    }

    @Test
    fun scanner_shouldIgnoreCyrillicInCommentsAndKDoc() {
        val cyrillicWord: String = buildSampleCyrillicWord()
        val sourceText: String = """
            package sample

            /**
             * $cyrillicWord KDoc documentation.
             */
            class EnglishClass {
                // $cyrillicWord single-line comment
                /* $cyrillicWord block /* nested $cyrillicWord */ comment */
                fun getGreeting(): String = "Hello, world!"
            }
        """.trimIndent()

        val violations: List<String> = CyrillicCodeScanner.findViolations(
            sourceText = sourceText,
            filePath = "Sample.kt",
        )

        assertTrue("Expected no violations, got:\n${violations.joinToString(separator = "\n")}", violations.isEmpty())
    }

    @Test
    fun scanner_shouldDetectCyrillicInCodeStringsAndIdentifiers() {
        val cyrillicWord: String = buildSampleCyrillicWord()
        val escapedCyrillic: String = "\\" + "u041F"
        val sourceText: String = """
            package sample

            class Sample {
                val $cyrillicWord: String = "$cyrillicWord"
                val escaped: String = "$escapedCyrillic"
                val escapedChar: Char = '$escapedCyrillic'
            }
        """.trimIndent()

        val violations: List<String> = CyrillicCodeScanner.findViolations(
            sourceText = sourceText,
            filePath = "Sample.kt",
        )

        assertTrue(
            "Expected at least four violations for identifier, string literal and Unicode escapes.",
            violations.size >= 4,
        )
    }

    private fun buildSampleCyrillicWord(): String = String(
        chars = charArrayOf(
            0x041F.toChar(),
            0x0440.toChar(),
            0x0438.toChar(),
            0x0432.toChar(),
            0x0435.toChar(),
            0x0442.toChar(),
        ),
    )
}
