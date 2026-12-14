package com.dev.dockcore.sdui.infrastructure

import org.jetbrains.kotlin.com.intellij.openapi.util.text.LineColumn
import org.jetbrains.kotlin.com.intellij.openapi.util.text.StringUtil
import org.jetbrains.kotlin.com.intellij.psi.tree.IElementType
import org.jetbrains.kotlin.lexer.KotlinLexer
import org.jetbrains.kotlin.lexer.KtTokens

internal object CyrillicCodeScanner {
    fun findViolations(sourceText: String, filePath: String): List<String> {
        val lexer: KotlinLexer = KotlinLexer()
            lexer.start(sourceText)

        val violations: MutableList<String> = mutableListOf()

        while (lexer.tokenType != null) {
            val tokenType: IElementType = lexer.tokenType!!
            val isIgnoredTrivia: Boolean =
                tokenType == KtTokens.WHITE_SPACE || KtTokens.COMMENTS.contains(tokenType)

            if (!isIgnoredTrivia) {
                val tokenText: String = lexer.tokenText
                val textToCheck: String = if (
                    tokenType == KtTokens.ESCAPE_SEQUENCE || tokenType == KtTokens.CHARACTER_LITERAL
                ) {
                    decodeUnicodeEscapes(raw = tokenText)
                } else {
                    tokenText
                }
                if (containsCyrillic(text = textToCheck)) {
                    val position: LineColumn = StringUtil.offsetToLineColumn(sourceText, lexer.tokenStart)
                    val line: Int = position.line + 1
                    val column: Int = position.column + 1
                    violations.add(element = "$filePath:$line:$column [$tokenType] $tokenText")
                }
            }

            lexer.advance()
        }

        return violations
    }

    private fun decodeUnicodeEscapes(raw: String): String {
        val result: StringBuilder = StringBuilder(raw.length)
        var index: Int = 0
        while (index < raw.length) {
            if (index + 5 < raw.length && raw[index] == '\\' && raw[index + 1] == 'u') {
                val hex: String = raw.substring(startIndex = index + 2, endIndex = index + 6)
                val codePoint: Int? = hex.toIntOrNull(radix = 16)
                if (codePoint != null) {
                    result.append(codePoint.toChar())
                    index += 6
                    continue
                }
            }
            result.append(raw[index])
            index += 1
        }
        return result.toString()
    }

    private fun containsCyrillic(text: CharSequence): Boolean =
        text.codePoints().anyMatch { codePoint: Int ->
            Character.UnicodeScript.of(codePoint) == Character.UnicodeScript.CYRILLIC
        }
}
