package com.dev.dockcore.data.results.errors

import com.dev.dockcore.R

data class HttpError(
    val statusCode: Int,
    override val message: String? = null
) : AppError(R.string.error_http, statusCode)
