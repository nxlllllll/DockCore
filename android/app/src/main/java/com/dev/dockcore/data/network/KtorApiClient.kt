package com.dev.dockcore.data.network

import com.dev.dockcore.data.results.AppResult
import com.dev.dockcore.data.results.Failure
import com.dev.dockcore.data.results.Success
import com.dev.dockcore.data.results.errors.HttpError
import com.dev.dockcore.data.results.errors.InvalidResponseError
import com.dev.dockcore.data.results.errors.NotConfiguredError
import io.ktor.client.HttpClient
import io.ktor.client.call.body
import io.ktor.client.request.prepareGet
import io.ktor.client.request.preparePost
import io.ktor.client.request.setBody
import io.ktor.client.statement.HttpResponse
import io.ktor.client.statement.HttpStatement
import io.ktor.http.ContentType
import io.ktor.http.contentType
import io.ktor.http.isSuccess
import io.ktor.util.reflect.TypeInfo
import java.io.IOException
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.withContext

internal class KtorApiClient(
    private val client: HttpClient,
    private val apiBaseUrl: String,
    private val decodingDispatcher: CoroutineDispatcher
) : IApiClient {
    override suspend fun <TResponse> get(
        route: String,
        responseType: ApiType<TResponse>
    ): AppResult<TResponse> = executeRequest(responseType = responseType) {
        client.prepareGet(urlString = "$apiBaseUrl$route")
    }

    override suspend fun <TRequest, TResponse> post(
        route: String,
        body: TRequest,
        bodyType: ApiType<TRequest>,
        responseType: ApiType<TResponse>
    ): AppResult<TResponse> = executeRequest(responseType = responseType) {
        client.preparePost(urlString = "$apiBaseUrl$route") {
            contentType(ContentType.Application.Json)
            setBody(body = body, bodyType = bodyType.toKtor())
        }
    }

    private suspend fun <T> executeRequest(
        responseType: ApiType<T>,
        prepare: suspend () -> HttpStatement
    ): AppResult<T> {
        if (apiBaseUrl.isEmpty())
            return Failure(error = NotConfiguredError())

        return try {
            val statement: HttpStatement = prepare()
            statement.execute { response ->
                if (!response.status.isSuccess())
                    return@execute Failure(error = HttpError(statusCode = response.status.value))

                decodeBody(response = response, responseType = responseType)
            }
        } catch (exception: IOException) {
            currentCoroutineContext().ensureActive()
            Failure(error = exception.toAppError())
        }
    }

    private suspend fun <T> decodeBody(
        response: HttpResponse,
        responseType: ApiType<T>
    ): AppResult<T> = try {
        val value: T = withContext(decodingDispatcher) {
            response.body(typeInfo = responseType.toKtor())
        }
        Success(value = value)
    } catch (exception: Exception) {
        if (!exception.isInvalidResponse())
            throw exception

        Failure(error = InvalidResponseError())
    }
}

private fun ApiType<*>.toKtor(): TypeInfo =
    TypeInfo(type = raw, kotlinType = type)
