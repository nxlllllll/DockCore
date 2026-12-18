package com.dev.dockcore.data.network.interceptors

import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import okhttp3.Interceptor
import okhttp3.Response

internal object RetryAfterInterceptor : Interceptor {
    // Match OkHttp 5.5.1's digit check. On Android, \d includes Unicode digits that Integer.valueOf may reject.
    private val delayDigits: Regex = Regex("\\d+")

    private val retryAfterStatusCodes: Set<Int> = setOf(
        HttpStatusCode.RequestTimeout.value,
        HttpStatusCode.ServiceUnavailable.value
    )

    override fun intercept(chain: Interceptor.Chain): Response {
        val response: Response = chain.proceed(request = chain.request())
        if (response.code !in retryAfterStatusCodes)
            return response

        val retryAfter: String = response.header(name = HttpHeaders.RetryAfter)
            ?: return response

        if (!retryAfter.isUnparseableDelay())
            return response

        return response.newBuilder()
            .header(name = HttpHeaders.RetryAfter, value = Int.MAX_VALUE.toString())
            .build()
    }

    private fun String.isUnparseableDelay(): Boolean =
        delayDigits.matches(this) && toIntOrNull() == null
}
