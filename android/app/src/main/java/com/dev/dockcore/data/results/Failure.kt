package com.dev.dockcore.data.results

import com.dev.dockcore.data.results.errors.AppError

data class Failure(val error: AppError) : AppResult<Nothing>
