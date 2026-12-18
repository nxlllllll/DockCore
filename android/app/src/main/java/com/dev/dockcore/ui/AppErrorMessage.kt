package com.dev.dockcore.ui

import androidx.compose.runtime.Composable
import androidx.compose.ui.res.stringResource
import com.dev.dockcore.data.results.errors.AppError

val AppError.localizedMessage: String
    @Composable
    get() = message?.takeIf { it.isNotBlank() } ?: stringResource(resourceId, *formatArgs)
