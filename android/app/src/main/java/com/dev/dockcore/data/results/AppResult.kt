package com.dev.dockcore.data.results

import com.dev.dockcore.data.results.errors.AppError

sealed interface AppResult<out T> {
    val isSuccess: Boolean
        get() = this is Success

    val isFailure: Boolean
        get() = this is Failure

    fun valueOrNull(): T? {
        return when (this) {
            is Success -> value
            is Failure -> null
        }
    }

    fun errorOrNull(): AppError? {
        return when (this) {
            is Success -> null
            is Failure -> error
        }
    }
}

inline fun <T> AppResult<T>.getOrElse(onFailure: (AppError) -> T): T {
    return when (this) {
        is Success -> value
        is Failure -> onFailure(error)
    }
}

inline fun <T> AppResult<T>.onSuccess(action: (T) -> Unit): AppResult<T> {
    if (this is Success)
        action(value)

    return this
}

inline fun <T> AppResult<T>.onFailure(action: (AppError) -> Unit): AppResult<T> {
    if (this is Failure)
        action(error)

    return this
}

inline fun <T, R> AppResult<T>.map(transform: (T) -> R): AppResult<R> {
    return when (this) {
        is Success -> Success(value = transform(value))
        is Failure -> this
    }
}

inline fun <T, R> AppResult<T>.flatMap(transform: (T) -> AppResult<R>): AppResult<R> {
    return when (this) {
        is Success -> transform(value)
        is Failure -> this
    }
}

inline fun <T, R> AppResult<T>.fold(onSuccess: (T) -> R, onFailure: (AppError) -> R): R {
    return when (this) {
        is Success -> onSuccess(value)
        is Failure -> onFailure(error)
    }
}
