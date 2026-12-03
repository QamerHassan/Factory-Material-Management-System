'use client';

import React, { useState, useEffect, useCallback } from 'react';
import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { AppShell } from '@/components/layout/AppShell';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { FormModal } from '@/components/common/FormModal';
import { recipesApi } from '@/lib/recipesApi';
import { masterDataApi } from '@/lib/masterDataApi';
import { RecipeDto, CreateRecipeDto, CreateRecipeLineDto } from '@/types/recipes';
import { Material, Unit } from '@/types/masterData';
import {
  ScrollText,
  Plus,
  Search,
  CheckCircle,
  Archive,
  Scale,
  Edit3,
  Layers,
  Sparkles,
  AlertCircle,
  Trash2,
  Package,
  ArrowRight,
} from 'lucide-react';

export default function RecipesPage() {
  const router = useRouter();
  const [recipes, setRecipes] = useState<RecipeDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [isLoading, setIsLoading] = useState(true);
  const [statusFilter, setStatusFilter] = useState<string>('ALL');
  const [searchQuery, setSearchQuery] = useState('');

  // Materials & Units lookups
  const [materials, setMaterials] = useState<Material[]>([]);
  const [units, setUnits] = useState<Unit[]>([]);

  // Create / Edit modal state
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [editingRecipe, setEditingRecipe] = useState<RecipeDto | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  // Form Fields
  const [formData, setFormData] = useState<{
    productId: string;
    name: string;
    description: string;
    outputQuantity: number;
    outputUnitId: string;
    expectedYield: number;
    lines: {
      materialId: string;
      quantity: number;
      unitId: string;
      allowedWastagePercentage: number;
      notes: string;
    }[];
  }>({
    productId: '',
    name: '',
    description: '',
    outputQuantity: 100,
    outputUnitId: '',
    expectedYield: 100,
    lines: [],
  });

  // Action Dialogs
  const [confirmAction, setConfirmAction] = useState<{
    type: 'activate' | 'retire';
    recipe: RecipeDto;
  } | null>(null);
  const [isActionLoading, setIsActionLoading] = useState(false);

  const fetchRecipes = useCallback(async () => {
    setIsLoading(true);
    try {
      const data = await recipesApi.getAll({
        status: statusFilter === 'ALL' ? undefined : statusFilter,
        page: 1,
        pageSize: 100,
      });
      setRecipes(data.items);
      setTotalCount(data.totalCount);
    } catch (err) {
      console.error('Failed to load recipes:', err);
    } finally {
      setIsLoading(false);
    }
  }, [statusFilter]);

  const loadLookups = useCallback(async () => {
    try {
      const [matsRes, unitsRes] = await Promise.all([
        masterDataApi.materials.getAll({ pageSize: 500 }),
        masterDataApi.units.getAll({ pageSize: 100 }),
      ]);
      setMaterials(matsRes.items);
      setUnits(unitsRes.items);
    } catch (err) {
      console.error('Failed to load lookups:', err);
    }
  }, []);

  useEffect(() => {
    fetchRecipes();
  }, [fetchRecipes]);

  useEffect(() => {
    loadLookups();
  }, [loadLookups]);

  // Filter recipes by search query
  const filteredRecipes = recipes.filter((r) => {
    if (!searchQuery.trim()) return true;
    const q = searchQuery.toLowerCase();
    return (
      r.name.toLowerCase().includes(q) ||
      r.productName.toLowerCase().includes(q) ||
      r.productCode.toLowerCase().includes(q) ||
      (r.description && r.description.toLowerCase().includes(q))
    );
  });

  // Eligible products for recipes (FINISHED_GOOD or SEMI_FINISHED)
  const productOptions = materials.filter(
    (m) => m.materialType === 'FINISHED_GOOD' || m.materialType === 'SEMI_FINISHED'
  );

  // Eligible ingredients (RAW_MATERIAL, PACKAGING, or SEMI_FINISHED)
  const ingredientOptions = materials.filter(
    (m) =>
      m.materialType === 'RAW_MATERIAL' ||
      m.materialType === 'PACKAGING' ||
      m.materialType === 'SEMI_FINISHED'
  );

  const handleOpenCreate = () => {
    setEditingRecipe(null);
    setFormError(null);
    const defaultProduct = productOptions[0];
    const defaultUnit = units[0];
    setFormData({
      productId: defaultProduct ? defaultProduct.id : '',
      name: '',
      description: '',
      outputQuantity: 100,
      outputUnitId: defaultProduct ? defaultProduct.unitId : defaultUnit ? defaultUnit.id : '',
      expectedYield: 100,
      lines: [
        {
          materialId: '',
          quantity: 1,
          unitId: defaultUnit ? defaultUnit.id : '',
          allowedWastagePercentage: 0,
          notes: '',
        },
      ],
    });
    setIsModalOpen(true);
  };

  const handleOpenEdit = (recipe: RecipeDto) => {
    setEditingRecipe(recipe);
    setFormError(null);
    setFormData({
      productId: recipe.productId,
      name: recipe.name,
      description: recipe.description || '',
      outputQuantity: recipe.outputQuantity,
      outputUnitId: recipe.outputUnitId,
      expectedYield: recipe.expectedYield,
      lines: recipe.lines.map((l) => ({
        materialId: l.materialId,
        quantity: l.quantity,
        unitId: l.unitId,
        allowedWastagePercentage: l.allowedWastagePercentage,
        notes: l.notes || '',
      })),
    });
    setIsModalOpen(true);
  };

  const handleAddLine = () => {
    const defaultUnit = units[0];
    setFormData((prev) => ({
      ...prev,
      lines: [
        ...prev.lines,
        {
          materialId: '',
          quantity: 1,
          unitId: defaultUnit ? defaultUnit.id : '',
          allowedWastagePercentage: 0,
          notes: '',
        },
      ],
    }));
  };

  const handleRemoveLine = (index: number) => {
    setFormData((prev) => ({
      ...prev,
      lines: prev.lines.filter((_, i) => i !== index),
    }));
  };

  const handleLineChange = (index: number, field: string, value: unknown) => {
    setFormData((prev) => {
      const updatedLines = [...prev.lines];
      updatedLines[index] = { ...updatedLines[index], [field]: value };

      // If material selected, default unit to material's stock unit
      if (field === 'materialId') {
        const mat = materials.find((m) => m.id === value);
        if (mat) {
          updatedLines[index].unitId = mat.unitId;
        }
      }

      return { ...prev, lines: updatedLines };
    });
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setFormError(null);

    if (!formData.name.trim()) {
      setFormError('Recipe name is required.');
      return;
    }
    if (!formData.productId && !editingRecipe) {
      setFormError('Please select a target product.');
      return;
    }
    if (!formData.outputUnitId) {
      setFormError('Please select an output unit.');
      return;
    }
    if (formData.outputQuantity <= 0) {
      setFormError('Output quantity must be greater than 0.');
      return;
    }
    if (formData.lines.length === 0) {
      setFormError('At least one ingredient line is required.');
      return;
    }
    for (let i = 0; i < formData.lines.length; i++) {
      const line = formData.lines[i];
      if (!line.materialId) {
        setFormError(`Line #${i + 1}: Please select a material.`);
        return;
      }
      if (line.quantity <= 0) {
        setFormError(`Line #${i + 1}: Quantity must be greater than 0.`);
        return;
      }
      if (!line.unitId) {
        setFormError(`Line #${i + 1}: Please select a unit.`);
        return;
      }
    }

    setIsSubmitting(true);
    try {
      const linesDto: CreateRecipeLineDto[] = formData.lines.map((l) => ({
        materialId: l.materialId,
        quantity: Number(l.quantity),
        unitId: l.unitId,
        allowedWastagePercentage: Number(l.allowedWastagePercentage || 0),
        notes: l.notes.trim() || undefined,
      }));

      if (editingRecipe) {
        await recipesApi.update(editingRecipe.id, {
          name: formData.name.trim(),
          description: formData.description.trim() || undefined,
          outputQuantity: Number(formData.outputQuantity),
          outputUnitId: formData.outputUnitId,
          expectedYield: Number(formData.expectedYield || 100),
          lines: linesDto,
        });
      } else {
        const createDto: CreateRecipeDto = {
          productId: formData.productId,
          name: formData.name.trim(),
          description: formData.description.trim() || undefined,
          outputQuantity: Number(formData.outputQuantity),
          outputUnitId: formData.outputUnitId,
          expectedYield: Number(formData.expectedYield || 100),
          lines: linesDto,
        };
        await recipesApi.create(createDto);
      }

      setIsModalOpen(false);
      fetchRecipes();
    } catch (err: unknown) {
      const msg =
        (err as { response?: { data?: { message?: string } } })?.response?.data?.message ||
        (err instanceof Error ? err.message : 'Failed to save recipe.');
      setFormError(msg);
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleExecuteAction = async () => {
    if (!confirmAction) return;
    setIsActionLoading(true);
    try {
      if (confirmAction.type === 'activate') {
        await recipesApi.activate(confirmAction.recipe.id);
      } else {
        await recipesApi.retire(confirmAction.recipe.id);
      }
      setConfirmAction(null);
      fetchRecipes();
    } catch (err: unknown) {
      const msg =
        (err as { response?: { data?: { message?: string } } })?.response?.data?.message ||
        'Action failed.';
      alert(msg);
    } finally {
      setIsActionLoading(false);
    }
  };

  const renderStatusBadge = (status: string) => {
    switch (status) {
      case 'ACTIVE':
        return (
          <span
            className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold tracking-wide"
            style={{
              background: 'rgba(16, 185, 129, 0.12)',
              color: '#10b981',
              border: '1px solid rgba(16, 185, 129, 0.3)',
            }}
          >
            <span className="w-1.5 h-1.5 rounded-full bg-emerald-500 animate-pulse" />
            ACTIVE
          </span>
        );
      case 'DRAFT':
        return (
          <span
            className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold tracking-wide"
            style={{
              background: 'rgba(245, 158, 11, 0.12)',
              color: '#f59e0b',
              border: '1px solid rgba(245, 158, 11, 0.3)',
            }}
          >
            <span className="w-1.5 h-1.5 rounded-full bg-amber-500" />
            DRAFT
          </span>
        );
      case 'RETIRED':
        return (
          <span
            className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold tracking-wide"
            style={{
              background: 'var(--bg-elevated)',
              color: 'var(--text-muted)',
              border: '1px solid var(--border-base)',
            }}
          >
            <span className="w-1.5 h-1.5 rounded-full bg-zinc-400" />
            RETIRED
          </span>
        );
      default:
        return <span>{status}</span>;
    }
  };

  return (
    <AppShell
      allowedRoles={['ADMIN', 'PRODUCTION']}
      pageTitle="Bill of Materials & Recipes"
      pageSubtitle="Manage master formulas, production batch sizes, ingredient lines, and stock scaling."
    >
      <div className="space-y-6">
        {/* Top Control Bar */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div className="flex items-center gap-3 flex-1 max-w-lg">
            <div className="relative flex-1">
              <Search className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2 text-zinc-400" />
              <input
                type="text"
                placeholder="Search recipe, product name or code..."
                value={searchQuery}
                onChange={(e) => setSearchQuery(e.target.value)}
                className="w-full pl-9 pr-4 py-2 rounded-xl text-sm border bg-[var(--bg-surface)] text-[var(--text-primary)] border-[var(--border-base)] focus:outline-none focus:ring-2 focus:ring-cyan-500"
              />
            </div>

            {/* Status Filter */}
            <div className="flex bg-[var(--bg-elevated)] p-1 rounded-xl border border-[var(--border-base)]">
              {(['ALL', 'ACTIVE', 'DRAFT', 'RETIRED'] as const).map((s) => (
                <button
                  key={s}
                  onClick={() => setStatusFilter(s)}
                  className={`px-3 py-1 text-xs font-medium rounded-lg transition-all ${
                    statusFilter === s
                      ? 'bg-[var(--bg-surface)] text-[var(--color-primary)] shadow-sm font-semibold'
                      : 'text-[var(--text-secondary)] hover:text-[var(--text-primary)]'
                  }`}
                >
                  {s}
                </button>
              ))}
            </div>
          </div>

          <button
            onClick={handleOpenCreate}
            className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl font-medium text-sm transition-all shadow-sm"
            style={{
              background: 'var(--color-primary)',
              color: 'var(--color-primary-fg)',
            }}
          >
            <Plus className="w-4 h-4" />
            <span>Create New Recipe</span>
          </button>
        </div>

        {/* Recipes Table / Cards */}
        {isLoading ? (
          <div className="py-20 flex flex-col items-center justify-center gap-3 text-zinc-400">
            <div className="w-8 h-8 border-2 border-cyan-500 border-t-transparent rounded-full animate-spin" />
            <p className="text-sm">Loading bakery formulas & recipes...</p>
          </div>
        ) : filteredRecipes.length === 0 ? (
          <div
            className="p-12 text-center rounded-2xl border border-[var(--border-base)] bg-[var(--bg-surface)]"
          >
            <ScrollText className="w-12 h-12 mx-auto mb-3 text-zinc-400" />
            <h3 className="text-base font-semibold text-[var(--text-primary)]">No recipes found</h3>
            <p className="text-sm text-[var(--text-secondary)] max-w-md mx-auto mt-1 mb-4">
              {searchQuery
                ? 'No recipes match your search query.'
                : 'Create your first Bill of Materials (BOM) recipe to define standard batch sizes and ingredient ratios.'}
            </p>
            <button
              onClick={handleOpenCreate}
              className="inline-flex items-center gap-2 px-4 py-2 rounded-xl text-sm font-medium bg-[var(--color-primary)] text-[var(--color-primary-fg)]"
            >
              <Plus className="w-4 h-4" />
              Create Recipe
            </button>
          </div>
        ) : (
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5">
            {filteredRecipes.map((recipe) => (
              <div
                key={recipe.id}
                className="flex flex-col rounded-2xl border border-[var(--border-base)] bg-[var(--bg-surface)] p-5 transition-all hover:shadow-md hover:border-cyan-500/50"
              >
                {/* Header */}
                <div className="flex items-start justify-between gap-3 mb-3">
                  <div>
                    <div className="flex items-center gap-2 mb-1">
                      <span className="text-xs font-mono font-bold px-2 py-0.5 rounded-md bg-zinc-800 text-cyan-400 border border-zinc-700">
                        {recipe.productCode}
                      </span>
                      <span className="text-xs font-medium px-2 py-0.5 rounded-md bg-[var(--bg-elevated)] text-[var(--text-secondary)]">
                        v{recipe.version}
                      </span>
                    </div>
                    <h3 className="text-base font-bold text-[var(--text-primary)] line-clamp-1">
                      {recipe.name}
                    </h3>
                    <p className="text-xs text-[var(--text-secondary)] flex items-center gap-1.5 mt-0.5">
                      <Package className="w-3.5 h-3.5 text-zinc-400" />
                      <span>{recipe.productName}</span>
                    </p>
                  </div>
                  <div>{renderStatusBadge(recipe.status)}</div>
                </div>

                {recipe.description && (
                  <p className="text-xs text-[var(--text-secondary)] line-clamp-2 mb-4">
                    {recipe.description}
                  </p>
                )}

                {/* Batch metrics pill */}
                <div className="grid grid-cols-2 gap-2 p-3 rounded-xl bg-[var(--bg-elevated)] border border-[var(--border-base)] mb-4 mt-auto text-xs">
                  <div>
                    <div className="text-[var(--text-muted)] font-medium">Standard Output</div>
                    <div className="font-semibold text-[var(--text-primary)] mt-0.5">
                      {recipe.outputQuantity.toLocaleString()} {recipe.outputUnitAbbreviation}
                    </div>
                  </div>
                  <div>
                    <div className="text-[var(--text-muted)] font-medium">Yield / Ingredients</div>
                    <div className="font-semibold text-[var(--text-primary)] mt-0.5">
                      {recipe.expectedYield}% yield • {recipe.lines.length} items
                    </div>
                  </div>
                </div>

                {/* Actions */}
                <div className="flex items-center justify-between pt-3 border-t border-[var(--border-base)] gap-2">
                  <Link
                    href={`/admin/recipes/${recipe.id}`}
                    className="flex-1 inline-flex items-center justify-center gap-1.5 px-3 py-2 rounded-xl text-xs font-semibold transition-colors bg-cyan-500/10 text-cyan-400 hover:bg-cyan-500/20 border border-cyan-500/30"
                  >
                    <Scale className="w-3.5 h-3.5" />
                    <span>Scale & Shortages</span>
                  </Link>

                  {recipe.status !== 'RETIRED' && (
                    <button
                      onClick={() => handleOpenEdit(recipe)}
                      title="Edit Recipe"
                      className="p-2 rounded-xl text-zinc-400 hover:text-zinc-200 hover:bg-[var(--bg-elevated)] border border-transparent hover:border-[var(--border-base)]"
                    >
                      <Edit3 className="w-3.5 h-3.5" />
                    </button>
                  )}

                  {recipe.status === 'DRAFT' && (
                    <button
                      onClick={() => setConfirmAction({ type: 'activate', recipe })}
                      title="Activate Recipe"
                      className="p-2 rounded-xl text-emerald-400 hover:text-emerald-300 hover:bg-emerald-500/10 border border-transparent hover:border-emerald-500/30"
                    >
                      <CheckCircle className="w-3.5 h-3.5" />
                    </button>
                  )}

                  {recipe.status === 'ACTIVE' && (
                    <button
                      onClick={() => setConfirmAction({ type: 'retire', recipe })}
                      title="Retire Recipe"
                      className="p-2 rounded-xl text-amber-400 hover:text-amber-300 hover:bg-amber-500/10 border border-transparent hover:border-amber-500/30"
                    >
                      <Archive className="w-3.5 h-3.5" />
                    </button>
                  )}
                </div>
              </div>
            ))}
          </div>
        )}
      </div>

      {/* Create / Edit Form Modal */}
      <FormModal
        isOpen={isModalOpen}
        onClose={() => setIsModalOpen(false)}
        onSubmit={handleSubmit}
        title={editingRecipe ? `Edit Recipe: ${editingRecipe.name}` : 'Create New Bill of Materials (BOM)'}
        subtitle="Define production formula, standard batch output, and ingredient lines."
        maxWidth="2xl"
        isLoading={isSubmitting}
        error={formError}
        submitText={editingRecipe ? 'Save Changes' : 'Create Recipe'}
      >
        <div className="space-y-5">

          {/* Master Info */}
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <div>
              <label className="block text-xs font-semibold text-[var(--text-secondary)] mb-1">
                Target Product *
              </label>
              <select
                disabled={!!editingRecipe}
                value={formData.productId}
                onChange={(e) => {
                  const pId = e.target.value;
                  const selectedMat = materials.find((m) => m.id === pId);
                  setFormData((prev) => ({
                    ...prev,
                    productId: pId,
                    name: prev.name || (selectedMat ? `Standard Formula - ${selectedMat.name}` : ''),
                    outputUnitId: selectedMat ? selectedMat.unitId : prev.outputUnitId,
                  }));
                }}
                className="w-full px-3 py-2 rounded-xl text-sm border bg-[var(--bg-elevated)] text-[var(--text-primary)] border-[var(--border-base)] disabled:opacity-50"
              >
                <option value="">-- Select Finished Good / Semi-Finished --</option>
                {productOptions.map((p) => (
                  <option key={p.id} value={p.id}>
                    [{p.materialCode}] {p.name} ({p.materialType})
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="block text-xs font-semibold text-[var(--text-secondary)] mb-1">
                Recipe Formula Name *
              </label>
              <input
                type="text"
                placeholder="e.g. Standard White Bread Loaf 500g"
                value={formData.name}
                onChange={(e) => setFormData((prev) => ({ ...prev, name: e.target.value }))}
                className="w-full px-3 py-2 rounded-xl text-sm border bg-[var(--bg-elevated)] text-[var(--text-primary)] border-[var(--border-base)]"
              />
            </div>
          </div>

          <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
            <div>
              <label className="block text-xs font-semibold text-[var(--text-secondary)] mb-1">
                Standard Output Quantity *
              </label>
              <input
                type="number"
                step="0.01"
                min="0.01"
                value={formData.outputQuantity}
                onChange={(e) =>
                  setFormData((prev) => ({ ...prev, outputQuantity: parseFloat(e.target.value) || 0 }))
                }
                className="w-full px-3 py-2 rounded-xl text-sm border bg-[var(--bg-elevated)] text-[var(--text-primary)] border-[var(--border-base)]"
              />
            </div>

            <div>
              <label className="block text-xs font-semibold text-[var(--text-secondary)] mb-1">
                Output Unit *
              </label>
              <select
                value={formData.outputUnitId}
                onChange={(e) => setFormData((prev) => ({ ...prev, outputUnitId: e.target.value }))}
                className="w-full px-3 py-2 rounded-xl text-sm border bg-[var(--bg-elevated)] text-[var(--text-primary)] border-[var(--border-base)]"
              >
                <option value="">-- Select Unit --</option>
                {units.map((u) => (
                  <option key={u.id} value={u.id}>
                    {u.name} ({u.abbreviation})
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="block text-xs font-semibold text-[var(--text-secondary)] mb-1">
                Expected Yield (%)
              </label>
              <input
                type="number"
                step="0.1"
                min="1"
                max="200"
                value={formData.expectedYield}
                onChange={(e) =>
                  setFormData((prev) => ({ ...prev, expectedYield: parseFloat(e.target.value) || 100 }))
                }
                className="w-full px-3 py-2 rounded-xl text-sm border bg-[var(--bg-elevated)] text-[var(--text-primary)] border-[var(--border-base)]"
              />
            </div>
          </div>

          <div>
            <label className="block text-xs font-semibold text-[var(--text-secondary)] mb-1">
              Description / Notes
            </label>
            <textarea
              rows={2}
              placeholder="Production guidelines, baking temperature notes, mixing speed..."
              value={formData.description}
              onChange={(e) => setFormData((prev) => ({ ...prev, description: e.target.value }))}
              className="w-full px-3 py-2 rounded-xl text-sm border bg-[var(--bg-elevated)] text-[var(--text-primary)] border-[var(--border-base)]"
            />
          </div>

          {/* Dynamic Ingredient Lines */}
          <div className="pt-2">
            <div className="flex items-center justify-between mb-2">
              <h4 className="text-xs font-bold uppercase tracking-wider text-[var(--text-primary)] flex items-center gap-1.5">
                <Layers className="w-4 h-4 text-cyan-400" />
                <span>Ingredient Lines (Raw Materials / Packaging / Semi-Finished)</span>
              </h4>
              <button
                type="button"
                onClick={handleAddLine}
                className="inline-flex items-center gap-1 text-xs font-semibold text-cyan-400 hover:text-cyan-300"
              >
                <Plus className="w-3.5 h-3.5" />
                <span>Add Ingredient</span>
              </button>
            </div>

            <div className="space-y-3 max-h-72 overflow-y-auto pr-1">
              {formData.lines.map((line, idx) => (
                <div
                  key={idx}
                  className="flex items-start gap-2 p-3 rounded-xl border border-[var(--border-base)] bg-[var(--bg-elevated)]"
                >
                  <div className="grid grid-cols-1 sm:grid-cols-4 gap-2 flex-1">
                    {/* Material */}
                    <div className="sm:col-span-2">
                      <select
                        value={line.materialId}
                        onChange={(e) => handleLineChange(idx, 'materialId', e.target.value)}
                        className="w-full px-2.5 py-1.5 rounded-lg text-xs border bg-[var(--bg-surface)] text-[var(--text-primary)] border-[var(--border-base)]"
                      >
                        <option value="">-- Select Material --</option>
                        {ingredientOptions
                          .filter((m) => m.id !== formData.productId)
                          .map((m) => (
                            <option key={m.id} value={m.id}>
                              [{m.materialCode}] {m.name} ({m.materialType})
                            </option>
                          ))}
                      </select>
                    </div>

                    {/* Quantity & Unit */}
                    <div className="flex items-center gap-1">
                      <input
                        type="number"
                        step="0.001"
                        min="0.0001"
                        placeholder="Qty"
                        value={line.quantity}
                        onChange={(e) =>
                          handleLineChange(idx, 'quantity', parseFloat(e.target.value) || 0)
                        }
                        className="w-20 px-2 py-1.5 rounded-lg text-xs border bg-[var(--bg-surface)] text-[var(--text-primary)] border-[var(--border-base)]"
                      />
                      <select
                        value={line.unitId}
                        onChange={(e) => handleLineChange(idx, 'unitId', e.target.value)}
                        className="flex-1 px-2 py-1.5 rounded-lg text-xs border bg-[var(--bg-surface)] text-[var(--text-primary)] border-[var(--border-base)]"
                      >
                        {units.map((u) => (
                          <option key={u.id} value={u.id}>
                            {u.abbreviation}
                          </option>
                        ))}
                      </select>
                    </div>

                    {/* Wastage % */}
                    <div className="flex items-center gap-1">
                      <input
                        type="number"
                        step="0.1"
                        min="0"
                        max="100"
                        placeholder="Wastage %"
                        value={line.allowedWastagePercentage}
                        onChange={(e) =>
                          handleLineChange(
                            idx,
                            'allowedWastagePercentage',
                            parseFloat(e.target.value) || 0
                          )
                        }
                        className="w-20 px-2 py-1.5 rounded-lg text-xs border bg-[var(--bg-surface)] text-[var(--text-primary)] border-[var(--border-base)]"
                      />
                      <span className="text-[10px] text-zinc-400">% waste</span>
                    </div>
                  </div>

                  <button
                    type="button"
                    onClick={() => handleRemoveLine(idx)}
                    className="p-1.5 text-zinc-400 hover:text-rose-400 rounded-lg hover:bg-rose-500/10"
                    title="Remove Line"
                  >
                    <Trash2 className="w-3.5 h-3.5" />
                  </button>
                </div>
              ))}
            </div>
          </div>

        </div>
      </FormModal>

      {/* Confirmation Dialog */}
      <ConfirmDialog
        isOpen={!!confirmAction}
        onCancel={() => setConfirmAction(null)}
        onConfirm={handleExecuteAction}
        title={
          confirmAction?.type === 'activate'
            ? `Activate Formula "${confirmAction.recipe.name}"?`
            : `Retire Formula "${confirmAction?.recipe.name}"?`
        }
        message={
          confirmAction?.type === 'activate'
            ? 'Activating this formula will set it as the official production BOM. Note: Only ONE version per product may be active at any time.'
            : 'Retiring this formula will prevent it from being used for new production batches.'
        }
        confirmText={confirmAction?.type === 'activate' ? 'Activate Recipe' : 'Retire Recipe'}
        isDestructive={confirmAction?.type === 'retire'}
        isLoading={isActionLoading}
      />
    </AppShell>
  );
}
