package com.dev.dockcore.data.results.errors

import com.dev.dockcore.R

data class NotConfiguredError(override val message: String? = null) :
    AppError(R.string.error_not_configured)
