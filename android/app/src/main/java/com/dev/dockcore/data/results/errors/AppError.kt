package com.dev.dockcore.data.results.errors

import androidx.annotation.StringRes

sealed class AppError(
    @StringRes val resourceId: Int,
    vararg val formatArgs: Any) {
    abstract val message: String?
}
