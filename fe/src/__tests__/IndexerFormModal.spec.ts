/*
 * Listenarr - Audiobook Management System
 * Copyright (C) 2024-2026 Listenarr Contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published
 * by the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
 * GNU Affero General Public License for more details.
 *
 * You should have received a copy of the GNU Affero General Public License
 * along with this program. If not, see <https://www.gnu.org/licenses/>.
 */
import { describe, it, expect, vi, beforeEach } from 'vitest'
import { mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import IndexerFormModal from '@/components/settings/IndexerFormModal.vue'
import { testIndexerDraft, updateIndexer } from '@/services/api'
import { useToast } from '@/services/toastService'

vi.mock('@/services/api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('@/services/api')>()
  return {
    ...actual,
    testIndexerDraft: vi.fn(async () => ({
      success: true,
      message: 'ok',
      indexer: {},
    })),
    createIndexer: vi.fn(),
    updateIndexer: vi.fn(),
  }
})

describe('IndexerFormModal', () => {
  beforeEach(() => {
    vi.mocked(testIndexerDraft).mockClear()
    vi.mocked(updateIndexer).mockReset()
    useToast().toasts.splice(0)
  })

  it('renders API key input as PasswordInput for Newznab/Torznab', async () => {
    const wrapper = mount(IndexerFormModal, {
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 1,
        name: 'Test Indexer',
        implementation: 'Newznab',
        url: 'https://example.test',
        apiKey: 'secret',
      } as unknown,
    })
    await wrapper.vm.$nextTick()

    // PasswordInput is a child component; assert it exists and its `modelValue` is populated
    const pwdComp = wrapper.findComponent({ name: 'PasswordInput' })
    expect(pwdComp.exists()).toBe(true)
    expect(pwdComp.props('modelValue')).toBe('secret')
  })

  it('tests existing indexer with REDACTED api key by sending id and omitting the placeholder', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'Test Indexer',
        type: 'Usenet',
        implementation: 'Newznab',
        url: 'https://indexer.example.test',
        apiKey: 'REDACTED',
        categories: '3030',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: '',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    await (wrapper.vm as unknown as { testConnection: () => Promise<void> }).testConnection()

    expect(testIndexerDraft).toHaveBeenCalledTimes(1)
    const payload = vi.mocked(testIndexerDraft).mock.calls[0][0] as {
      id?: number
      apiKey?: string
    }
    expect(payload.id).toBe(42)
    expect(payload.apiKey).toBe('')
    expect(JSON.stringify(payload)).not.toContain('REDACTED')
    wrapper.unmount()
  })

  it('does not attach id when testing a new indexer draft', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })
    await wrapper.vm.$nextTick()

    await (wrapper.vm as unknown as { testConnection: () => Promise<void> }).testConnection()

    expect(testIndexerDraft).toHaveBeenCalledTimes(1)
    const payload = vi.mocked(testIndexerDraft).mock.calls[0][0] as { id?: number }
    expect(payload.id).toBeUndefined()
    wrapper.unmount()
  })

  it('sends a newly typed API key without attaching id', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'Test Indexer',
        type: 'Usenet',
        implementation: 'Newznab',
        url: 'https://indexer.example.test',
        apiKey: 'REDACTED',
        categories: '3030',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: '',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    const pwdComp = wrapper.findComponent({ name: 'PasswordInput' })
    await pwdComp.setValue('typed-new-key')
    await (wrapper.vm as unknown as { testConnection: () => Promise<void> }).testConnection()

    expect(testIndexerDraft).toHaveBeenCalledTimes(1)
    const payload = vi.mocked(testIndexerDraft).mock.calls[0][0] as {
      id?: number
      apiKey?: string
    }
    expect(payload.id).toBeUndefined()
    expect(payload.apiKey).toBe('typed-new-key')
    wrapper.unmount()
  })

  it('does not attach id when the draft URL no longer matches the stored indexer', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'Test Indexer',
        type: 'Usenet',
        implementation: 'Newznab',
        url: 'https://indexer.example.test',
        apiKey: 'REDACTED',
        categories: '3030',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: '',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    const urlInput = wrapper.find('#url')
    await urlInput.setValue('https://attacker.example.test')
    await (wrapper.vm as unknown as { testConnection: () => Promise<void> }).testConnection()

    const payload = vi.mocked(testIndexerDraft).mock.calls[0][0] as {
      id?: number
      apiKey?: string
      url?: string
    }
    expect(payload.id).toBeUndefined()
    expect(payload.url).toBe('https://attacker.example.test')
    expect(payload.apiKey).toBe('')
    wrapper.unmount()
  })

  it('does not attach id when only the URL path case changed', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'Test Indexer',
        type: 'Usenet',
        implementation: 'Newznab',
        url: 'https://indexer.example.test/Trusted',
        apiKey: 'REDACTED',
        categories: '3030',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: '',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    const urlInput = wrapper.find('#url')
    await urlInput.setValue('https://indexer.example.test/trusted')
    await (wrapper.vm as unknown as { testConnection: () => Promise<void> }).testConnection()

    const payload = vi.mocked(testIndexerDraft).mock.calls[0][0] as {
      id?: number
      url?: string
    }
    expect(payload.id).toBeUndefined()
    expect(payload.url).toBe('https://indexer.example.test/trusted')
    wrapper.unmount()
  })

  it('clears the REDACTED API key and prompts re-entry when the URL changes', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'Test Indexer',
        type: 'Usenet',
        implementation: 'Newznab',
        url: 'https://indexer.example.test',
        apiKey: 'REDACTED',
        categories: '3030',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: '',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    await wrapper.find('#url').setValue('https://attacker.example.test')
    await wrapper.vm.$nextTick()

    const pwdComp = wrapper.findComponent({ name: 'PasswordInput' })
    expect(pwdComp.props('modelValue')).toBe('')
    expect(wrapper.find('[data-testid="secret-reentry-hint"]').exists()).toBe(true)
    wrapper.unmount()
  })

  it('restores the REDACTED API key when the URL is reverted to the stored endpoint', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'Test Indexer',
        type: 'Usenet',
        implementation: 'Newznab',
        url: 'https://indexer.example.test',
        apiKey: 'REDACTED',
        categories: '3030',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: '',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    await wrapper.find('#url').setValue('https://attacker.example.test')
    await wrapper.vm.$nextTick()
    expect(wrapper.findComponent({ name: 'PasswordInput' }).props('modelValue')).toBe('')

    await wrapper.find('#url').setValue('https://indexer.example.test')
    await wrapper.vm.$nextTick()
    expect(wrapper.findComponent({ name: 'PasswordInput' }).props('modelValue')).toBe('REDACTED')
    expect(wrapper.find('[data-testid="secret-reentry-hint"]').exists()).toBe(false)
    wrapper.unmount()
  })

  it('does not restore REDACTED after the user intentionally clears the API key', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'Test Indexer',
        type: 'Usenet',
        implementation: 'Newznab',
        url: 'https://indexer.example.test',
        apiKey: 'REDACTED',
        categories: '3030',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: '',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    const pwdInput = wrapper.findComponent({ name: 'PasswordInput' }).find('input')
    await pwdInput.setValue('')
    await wrapper.vm.$nextTick()
    expect(wrapper.findComponent({ name: 'PasswordInput' }).props('modelValue')).toBe('')

    await wrapper.find('#url').setValue('https://attacker.example.test')
    await wrapper.vm.$nextTick()
    await wrapper.find('#url').setValue('https://indexer.example.test')
    await wrapper.vm.$nextTick()

    expect(wrapper.findComponent({ name: 'PasswordInput' }).props('modelValue')).toBe('')
    wrapper.unmount()
  })

  it('does not restore REDACTED after the user types then clears the API key following a watcher clear', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'Test Indexer',
        type: 'Usenet',
        implementation: 'Newznab',
        url: 'https://indexer.example.test',
        apiKey: 'REDACTED',
        categories: '3030',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: '',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    await wrapper.find('#url').setValue('https://attacker.example.test')
    await wrapper.vm.$nextTick()
    expect(wrapper.findComponent({ name: 'PasswordInput' }).props('modelValue')).toBe('')

    const pwdInput = wrapper.findComponent({ name: 'PasswordInput' }).find('input')
    await pwdInput.setValue('replacement-key')
    await wrapper.vm.$nextTick()
    await pwdInput.setValue('')
    await wrapper.vm.$nextTick()

    await wrapper.find('#url').setValue('https://indexer.example.test')
    await wrapper.vm.$nextTick()

    expect(wrapper.findComponent({ name: 'PasswordInput' }).props('modelValue')).toBe('')
    wrapper.unmount()
  })

  it('resets watcher-cleared flags when switching indexers or reopening the modal', async () => {
    const indexerA = {
      id: 42,
      name: 'Indexer A',
      type: 'Usenet',
      implementation: 'Newznab',
      url: 'https://indexer-a.example.test',
      apiKey: 'REDACTED',
      categories: '3030',
      enableRss: true,
      enableAutomaticSearch: true,
      enableInteractiveSearch: true,
      enableAnimeStandardSearch: false,
      isEnabled: true,
      priority: 25,
      minimumAge: 0,
      retention: 0,
      maximumSize: 0,
      additionalSettings: '',
      createdAt: '2026-01-01T00:00:00Z',
      updatedAt: '2026-01-01T00:00:00Z',
    }
    const indexerB = {
      ...indexerA,
      id: 43,
      name: 'Indexer B',
      url: 'https://indexer-b.example.test',
      apiKey: '',
    }

    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({ editingIndexer: indexerA })
    await wrapper.vm.$nextTick()

    await wrapper.find('#url').setValue('https://attacker.example.test')
    await wrapper.vm.$nextTick()
    expect(wrapper.findComponent({ name: 'PasswordInput' }).props('modelValue')).toBe('')

    await wrapper.setProps({ editingIndexer: indexerB })
    await wrapper.vm.$nextTick()
    expect(wrapper.findComponent({ name: 'PasswordInput' }).props('modelValue')).toBe('')

    await wrapper.setProps({ editingIndexer: { ...indexerA } })
    await wrapper.vm.$nextTick()
    await wrapper.find('#url').setValue('https://attacker.example.test')
    await wrapper.vm.$nextTick()
    expect(wrapper.findComponent({ name: 'PasswordInput' }).props('modelValue')).toBe('')

    await wrapper.setProps({ visible: false })
    await wrapper.vm.$nextTick()
    await wrapper.setProps({ visible: true })
    await wrapper.vm.$nextTick()
    await wrapper.find('#url').setValue('https://indexer-a.example.test')
    await wrapper.vm.$nextTick()
    expect(wrapper.findComponent({ name: 'PasswordInput' }).props('modelValue')).toBe('')
    wrapper.unmount()
  })

  it('restores the REDACTED mam_id when the URL is reverted after a watcher clear', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'mam',
        type: 'Torrent',
        implementation: 'MyAnonamouse',
        url: 'https://www.myanonamouse.net',
        apiKey: '',
        categories: '',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: JSON.stringify({ mam_id: 'REDACTED' }),
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    await wrapper.find('#url').setValue('https://attacker.example.test')
    await wrapper.vm.$nextTick()
    expect((wrapper.find('#mam-id').element as HTMLInputElement).value).toBe('')

    await wrapper.find('#url').setValue('https://www.myanonamouse.net')
    await wrapper.vm.$nextTick()
    expect((wrapper.find('#mam-id').element as HTMLInputElement).value).toBe('REDACTED')
    wrapper.unmount()
  })

  it('does not restore REDACTED after the user intentionally clears mam_id', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'mam',
        type: 'Torrent',
        implementation: 'MyAnonamouse',
        url: 'https://www.myanonamouse.net',
        apiKey: '',
        categories: '',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: JSON.stringify({ mam_id: 'REDACTED' }),
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    await wrapper.find('#mam-id').setValue('')
    await wrapper.vm.$nextTick()

    await wrapper.find('#url').setValue('https://attacker.example.test')
    await wrapper.vm.$nextTick()
    await wrapper.find('#url').setValue('https://www.myanonamouse.net')
    await wrapper.vm.$nextTick()

    expect((wrapper.find('#mam-id').element as HTMLInputElement).value).toBe('')
    wrapper.unmount()
  })

  it('does not restore REDACTED after the user types then clears mam_id following a watcher clear', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'mam',
        type: 'Torrent',
        implementation: 'MyAnonamouse',
        url: 'https://www.myanonamouse.net',
        apiKey: '',
        categories: '',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: JSON.stringify({ mam_id: 'REDACTED' }),
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    await wrapper.find('#url').setValue('https://attacker.example.test')
    await wrapper.vm.$nextTick()
    expect((wrapper.find('#mam-id').element as HTMLInputElement).value).toBe('')

    await wrapper.find('#mam-id').setValue('replacement-mam')
    await wrapper.vm.$nextTick()
    await wrapper.find('#mam-id').setValue('')
    await wrapper.vm.$nextTick()

    await wrapper.find('#url').setValue('https://www.myanonamouse.net')
    await wrapper.vm.$nextTick()

    expect((wrapper.find('#mam-id').element as HTMLInputElement).value).toBe('')
    wrapper.unmount()
  })

  it('does not show the secret re-entry hint on the create form', async () => {
    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })
    await wrapper.vm.$nextTick()

    expect(wrapper.find('[data-testid="secret-reentry-hint"]').exists()).toBe(false)
    wrapper.unmount()
  })

  it('does not surface raw HTML error bodies from the API', async () => {
    vi.mocked(updateIndexer).mockRejectedValue({
      message: 'API error: 502 <html>Bad Gateway</html>',
      body: '<html>Bad Gateway</html>',
    })

    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'Test Indexer',
        type: 'Usenet',
        implementation: 'Newznab',
        url: 'https://indexer.example.test',
        apiKey: 'REDACTED',
        categories: '3030',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: '',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    await (wrapper.vm as unknown as { handleSubmit: () => Promise<void> }).handleSubmit()
    await wrapper.vm.$nextTick()

    expect(useToast().toasts.some((toast) => toast.message.includes('<html>'))).toBe(false)
    expect(useToast().toasts.some((toast) => toast.message === 'Failed to save indexer')).toBe(true)
    wrapper.unmount()
  })

  it('parseApiErrorMessage ignores JSON null and number bodies', async () => {
    const wrapper = mount(IndexerFormModal, {
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })
    const parse = (
      wrapper.vm as unknown as {
        parseApiErrorMessage: (error: unknown, fallback: string) => string
      }
    ).parseApiErrorMessage

    expect(parse({ body: 'null' }, 'Failed to save indexer')).toBe('Failed to save indexer')
    expect(parse({ body: '123' }, 'Failed to save indexer')).toBe('Failed to save indexer')
    expect(parse({ body: JSON.stringify({ message: 'typed' }) }, 'Failed to save indexer')).toBe(
      'typed',
    )
    expect(
      parse(
        {
          body: JSON.stringify({
            title: 'One or more validation errors occurred.',
            errors: { Url: ['The Url field is required.'] },
          }),
        },
        'Failed to save indexer',
      ),
    ).toBe('One or more validation errors occurred.: The Url field is required.')
    expect(
      parse({ body: JSON.stringify({ title: 'Conflict' }) }, 'Failed to save indexer'),
    ).toBe('Conflict')
    wrapper.unmount()
  })

  it('surfaces the indexer update validation error when the API rejects REDACTED on a URL change', async () => {
    vi.mocked(updateIndexer).mockRejectedValue({
      message: 'API error: 400',
      body: JSON.stringify({
        message:
          'Re-enter the API key. The indexer URL or implementation changed, so the stored key cannot be kept.',
      }),
    })

    const wrapper = mount(IndexerFormModal, {
      attachTo: document.body,
      global: { plugins: [createPinia()] },
      props: { visible: true, editingIndexer: null },
    })

    await wrapper.setProps({
      editingIndexer: {
        id: 42,
        name: 'Test Indexer',
        type: 'Usenet',
        implementation: 'Newznab',
        url: 'https://indexer.example.test',
        apiKey: 'REDACTED',
        categories: '3030',
        enableRss: true,
        enableAutomaticSearch: true,
        enableInteractiveSearch: true,
        enableAnimeStandardSearch: false,
        isEnabled: true,
        priority: 25,
        minimumAge: 0,
        retention: 0,
        maximumSize: 0,
        additionalSettings: '',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    })
    await wrapper.vm.$nextTick()

    await (wrapper.vm as unknown as { handleSubmit: () => Promise<void> }).handleSubmit()
    await wrapper.vm.$nextTick()

    expect(updateIndexer).toHaveBeenCalled()
    expect(useToast().toasts.some((toast) => toast.message.includes('Re-enter the API key'))).toBe(
      true,
    )
    wrapper.unmount()
  })
})
