package com.dev.dockcore.data.results.errors

import com.dev.dockcore.R

data class TimeoutError(override val message: String? = null) :
    AppError(R.string.error_timeout)
