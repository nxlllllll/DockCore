package com.dev.dockcore.data.network

import com.dev.dockcore.common.extensions.causes
import com.dev.dockcore.data.results.errors.AppError
import com.dev.dockcore.data.results.errors.NetworkError
import com.dev.dockcore.data.results.errors.TimeoutError
import io.ktor.client.call.NoTransformationFoundException
import io.ktor.client.network.sockets.ConnectTimeoutException
import io.ktor.client.network.sockets.SocketTimeoutException
import io.ktor.client.plugins.HttpRequestTimeoutException
import io.ktor.http.BadContentTypeFormatException
import io.ktor.serialization.ContentConvertException
import java.io.IOException
import kotlin.reflect.KClass
import kotlinx.coroutines.CancellationException

private val timeoutExceptions: List<KClass<out IOException>> = listOf(
    HttpRequestTimeoutException::class,
    ConnectTimeoutException::class,
    SocketTimeoutException::class
)

private val invalidResponseExceptions: List<KClass<out Exception>> = listOf(
    BadContentTypeFormatException::class,
    NoTransformationFoundException::class,
    ContentConvertException::class
)

internal fun IOException.toAppError(): AppError {
    var timedOut: Boolean = false
    for (exception: Throwable in causes()) {
        if (exception is CancellationException)
            throw exception

        if (exception.isTimeout())
            timedOut = true
    }

    return if (timedOut) TimeoutError() else NetworkError()
}

internal fun Exception.isInvalidResponse(): Boolean =
    invalidResponseExceptions.any { it.isInstance(this) }

private fun Throwable.isTimeout(): Boolean =
    timeoutExceptions.any { it.isInstance(this) }
