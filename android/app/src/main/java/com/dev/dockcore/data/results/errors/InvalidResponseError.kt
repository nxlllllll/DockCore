package com.dev.dockcore.data.results.errors

import com.dev.dockcore.R

data class InvalidResponseError(override val message: String? = null) :
    AppError(R.string.error_invalid_response)
