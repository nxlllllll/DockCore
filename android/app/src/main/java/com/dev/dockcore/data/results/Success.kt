package com.dev.dockcore.data.results

data class Success<T>(val value: T) : AppResult<T>
