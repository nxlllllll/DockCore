package com.dev.dockcore.ui

import androidx.compose.material3.Text
import androidx.compose.ui.test.junit4.ComposeContentTestRule
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.test.platform.app.InstrumentationRegistry
import com.dev.dockcore.R
import com.dev.dockcore.data.results.errors.AppError
import com.dev.dockcore.data.results.errors.HttpError
import com.dev.dockcore.data.results.errors.TimeoutError
import org.junit.Rule
import org.junit.Test

class AppErrorMessageTests {
    @get:Rule
    val compose: ComposeContentTestRule = createComposeRule()

    @Test
    fun explicitMessageOverridesDefault() {
        val message: String = "Could not load nodes."
        val error: AppError = TimeoutError(message = message)
        compose.setContent { Text(text = error.localizedMessage) }
        compose.onNodeWithText(message).assertExists()
    }

    @Test
    fun blankMessageFallsBackToResource() {
        val expected: String = InstrumentationRegistry.getInstrumentation().targetContext
            .getString(R.string.error_timeout)
        val error: AppError = TimeoutError(message = " ")
        compose.setContent { Text(text = error.localizedMessage) }
        compose.onNodeWithText(expected).assertExists()
    }

    @Test
    fun defaultHttpMessageIncludesStatusCode() {
        val expected: String = InstrumentationRegistry.getInstrumentation().targetContext
            .getString(R.string.error_http, 503)
        val error: AppError = HttpError(statusCode = 503)
        compose.setContent { Text(text = error.localizedMessage) }
        compose.onNodeWithText(expected).assertExists()
    }

    @Test
    fun explicitHttpMessageIsDisplayedAsLiteralText() {
        val message: String = "Service at 100% capacity"
        val error: AppError = HttpError(statusCode = 503, message = message)
        compose.setContent { Text(text = error.localizedMessage) }
        compose.onNodeWithText(message).assertExists()
    }
}
