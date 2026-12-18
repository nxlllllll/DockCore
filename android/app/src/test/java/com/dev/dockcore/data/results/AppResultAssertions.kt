package com.dev.dockcore.data.results

import com.dev.dockcore.data.results.errors.AppError

fun <T> AppResult<T>.assertSuccess(): T {
    return when (this) {
        is Success -> value
        is Failure -> throw AssertionError("Expected Success, but received Failure: $error")
    }
}

fun AppResult<*>.assertFailure(): AppError {
    return when (this) {
        is Success -> throw AssertionError("Expected Failure, but received Success")
        is Failure -> error
    }
}
