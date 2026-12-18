package com.dev.dockcore.data.results

import com.dev.dockcore.data.results.errors.HttpError
import kotlinx.coroutines.CancellationException
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertSame
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test

class AppResultTests {
    private val success: AppResult<String> = Success(value = "nodes")
    private val httpError: HttpError = HttpError(statusCode = 503)
    private val failure: AppResult<String> = Failure(error = httpError)

    @Test
    fun exposesOnlyTheSuccessfulValue() {
        assertTrue(success.isSuccess)
        assertFalse(success.isFailure)
        assertEquals("nodes", success.valueOrNull())
        assertNull(success.errorOrNull())
        assertEquals("nodes", success.getOrElse { error("Unexpected fallback") })
    }

    @Test
    fun providesTheErrorToTheFallback() {
        assertFalse(failure.isSuccess)
        assertTrue(failure.isFailure)
        assertNull(failure.valueOrNull())
        assertSame(httpError, failure.errorOrNull())
        assertEquals("offline", failure.getOrElse { error ->
            assertSame(httpError, error)
            "offline"
        })
    }

    @Test
    fun preservesSuccessfulNullWithoutCallingFallback() {
        val result: AppResult<String?> = Success(value = null)
        assertTrue(result.isSuccess)
        assertNull(result.valueOrNull())
        assertNull(result.getOrElse { error("Unexpected fallback") })
        assertNull(result.assertSuccess())
    }

    @Test
    fun callsOnlyTheMatchingActionAndReturnsOriginalResult() {
        val events: MutableList<String> = mutableListOf()
        val first: AppResult<String> = success
            .onSuccess { events.add(it) }
            .onFailure { error("Unexpected failure") }
        val second: AppResult<String> = failure
            .onSuccess { error("Unexpected success") }
            .onFailure { events.add("offline") }

        assertSame(success, first)
        assertSame(failure, second)
        assertEquals(listOf("nodes", "offline"), events)
    }

    @Test
    fun mapsValuesAndReturnsTheNextResultFromFlatMap() {
        val length: AppResult<Int> = success.map { it.length }
        assertEquals(Success(value = 5), length)
        assertEquals(success, length.flatMap { Success(value = "nodes".take(it)) })
        assertSame(failure, length.flatMap { failure })
    }

    @Test
    fun skipsBothTransformsAfterFailure() {
        val length: AppResult<Int> = failure.map { error("Unexpected map") }
        val next: AppResult<Int> = failure.flatMap { error("Unexpected flatMap") }
        assertSame(failure, length)
        assertSame(failure, next)
    }

    @Test
    fun foldsBothOutcomesIntoOneType() {
        assertEquals(5, success.fold(onSuccess = { it.length }, onFailure = { -1 }))
        assertEquals(-1, failure.fold(onSuccess = { it.length }, onFailure = { error ->
            assertSame(httpError, error)
            -1
        }))
    }

    @Test
    fun propagatesExceptionsAndCancellationFromTransforms() {
        assertThrows(IllegalStateException::class.java) {
            success.map { error("Invalid state") }
        }
        assertThrows(CancellationException::class.java) {
            success.flatMap<String, Int> { throw CancellationException("Cancelled") }
        }
    }

    @Test
    fun assertionsReportUnexpectedOutcomes() {
        val unexpectedFailure: AssertionError = assertThrows(AssertionError::class.java) {
            failure.assertSuccess()
        }
        assertTrue(unexpectedFailure.message.orEmpty().contains(httpError.toString()))
        assertThrows(AssertionError::class.java) { success.assertFailure() }
    }
}
