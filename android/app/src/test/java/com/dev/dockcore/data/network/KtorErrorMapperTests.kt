package com.dev.dockcore.data.network

import com.dev.dockcore.data.results.errors.NetworkError
import com.dev.dockcore.data.results.errors.TimeoutError
import java.io.IOException
import java.net.SocketTimeoutException
import kotlinx.coroutines.CancellationException
import org.junit.Assert.assertEquals
import org.junit.Assert.assertSame
import org.junit.Assert.assertThrows
import org.junit.Test

class KtorErrorMapperTests {
    @Test
    fun recognizesTimeoutBehindDifferentWrappers() {
        val failure: IOException = IOException(IllegalStateException(SocketTimeoutException()))

        assertEquals(TimeoutError(), failure.toAppError())
    }

    @Test
    fun propagatesCancellationEvenAfterFindingTimeout() {
        val cancellation: CancellationException = CancellationException("Left screen")
        val timeout: SocketTimeoutException = SocketTimeoutException()
        timeout.initCause(cancellation)

        val thrown: CancellationException = assertThrows(CancellationException::class.java) {
            IOException(timeout).toAppError()
        }
        assertSame(cancellation, thrown)
    }

    @Test(timeout = 1_000)
    fun stopsAtRepeatedCause() {
        val first: IOException = IOException()
        val second: IOException = IOException(first)
        first.initCause(second)

        assertEquals(NetworkError(), first.toAppError())
    }
}
