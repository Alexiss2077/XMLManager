using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;

namespace XMLManager
{
    public partial class MainForm : Form
    {
        // ── Estado 
        private XDocument?  _xdoc          = null;
        private string?     _rutaActual    = null;
        private bool        _modificado    = false;
        private bool        _esNuevo       = false;
        private bool        _actualizando  = false;   // evita recursión en eventos

        public MainForm()
        {
            InitializeComponent();
            AplicarEstilosGrid();
            ActualizarUI();
        }

        private void AplicarEstilosGrid()
        {
            gridPropiedades.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(50, 70, 140);
            gridPropiedades.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            gridPropiedades.ColumnHeadersDefaultCellStyle.Font      = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            gridPropiedades.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(240, 242, 255);
            gridPropiedades.Font = new Font("Segoe UI", 9f);
        }

        //  HANDLERS DEL DESIGNER

        private void tsmiNuevo_Click(object sender, EventArgs e)         => NuevoArchivo();
        private void tsmiAbrir_Click(object sender, EventArgs e)         => AbrirArchivo();
        private void tsmiGuardar_Click(object sender, EventArgs e)       => GuardarArchivo();
        private void tsmiGuardarComo_Click(object sender, EventArgs e)   => GuardarComo();
        private void tsmiEliminar_Click(object sender, EventArgs e)      => EliminarArchivo();
        private void tsmiSalir_Click(object sender, EventArgs e)         => Application.Exit();
        private void tsmiAgregarNodo_Click(object sender, EventArgs e)   => AgregarNodoHijo();
        private void tsmiAgregarAtributo_Click(object sender, EventArgs e) => AgregarAtributo();
        private void tsmiEliminarNodo_Click(object sender, EventArgs e)  => EliminarNodoSeleccionado();
        private void tsmiExpandir_Click(object sender, EventArgs e)      => treeXml.ExpandAll();
        private void tsmiContraer_Click(object sender, EventArgs e)      => treeXml.CollapseAll();
        private void tsmiVerXML_Click(object sender, EventArgs e)        => TogglePanelXmlRaw();
        private void tsmiRefrescarXML_Click(object sender, EventArgs e)  => RefrescarXmlRaw();
        private void treeXml_AfterSelect(object sender, TreeViewEventArgs e) => MostrarPropiedades(e.Node);
        private void treeXml_NodeMouseDoubleClick(object sender, TreeNodeMouseClickEventArgs e) => EditarNodoTexto(e.Node);
        private void gridPropiedades_CellEndEdit(object sender, DataGridViewCellEventArgs e)    => AplicarCambioPropiedad(e);
        private void MainForm_FormClosing(object sender, FormClosingEventArgs e) => ConfirmarSalida(e);

        // ════════════════════════════════════════════════════════════════
        //  OPERACIONES DE ARCHIVO
        // ════════════════════════════════════════════════════════════════

        private void NuevoArchivo()
        {
            if (!ConfirmarDescartarCambios()) return;

            using var dlg = new NuevoXmlDialog();
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            _rutaActual = dlg.RutaCompleta;
            _xdoc       = dlg.Documento;
            _esNuevo    = true;
            _modificado = false;

            CargarArbolDesdeXDoc();
            RefrescarXmlRaw();
            ActualizarUI();
            MostrarEstado($"Nuevo archivo XML: {Path.GetFileName(_rutaActual)}");
        }

        private void AbrirArchivo()
        {
            if (!ConfirmarDescartarCambios()) return;

            using var dlg = new OpenFileDialog
            {
                Title  = "Abrir archivo XML",
                Filter = "Archivos XML (*.xml)|*.xml|Todos los archivos (*.*)|*.*"
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore };
                using var reader = XmlReader.Create(dlg.FileName, settings);
                _xdoc       = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
                _rutaActual = dlg.FileName;
                _esNuevo    = false;
                _modificado = false;

                CargarArbolDesdeXDoc();
                RefrescarXmlRaw();
                ActualizarUI();

                int nodos = _xdoc.Descendants().Count();
                MostrarEstado($"Abierto: {Path.GetFileName(_rutaActual)}  —  {nodos} nodos");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al abrir el archivo:\n{ex.Message}", "Error XML",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void GuardarArchivo()
        {
            if (_xdoc == null || _rutaActual == null) return;
            if (_esNuevo) { GuardarComo(); return; }

            try
            {
                GuardarXDoc(_rutaActual);
                _modificado = false;
                _esNuevo    = false;
                ActualizarTitulo();
                MostrarEstado($"Guardado: {Path.GetFileName(_rutaActual)}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al guardar:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void GuardarComo()
        {
            if (_xdoc == null) return;

            using var dlg = new SaveFileDialog
            {
                Title    = "Guardar Como",
                Filter   = "Archivos XML (*.xml)|*.xml",
                FileName = _rutaActual != null ? Path.GetFileName(_rutaActual) : "nuevo.xml"
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                _rutaActual = dlg.FileName;
                GuardarXDoc(_rutaActual);
                _modificado = false;
                _esNuevo    = false;
                ActualizarUI();
                MostrarEstado($"Guardado como: {Path.GetFileName(_rutaActual)}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al guardar:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void EliminarArchivo()
        {
            if (_rutaActual == null) return;

            string nombre = Path.GetFileName(_rutaActual);
            var res = MessageBox.Show(
                $"¿Eliminar '{nombre}' del disco?",
                "Confirmar eliminación",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (res != DialogResult.Yes) return;

            try
            {
                if (!_esNuevo && File.Exists(_rutaActual))
                    File.Delete(_rutaActual);

                _xdoc       = null;
                _rutaActual = null;
                _modificado = false;
                _esNuevo    = false;

                treeXml.Nodes.Clear();
                gridPropiedades.Rows.Clear();
                txtXmlRaw.Clear();
                lblNodoInfo.Text = "Selecciona un nodo en el árbol XML para ver sus propiedades.";
                ActualizarUI();
                MostrarEstado($"Eliminado: {nombre}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al eliminar:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void GuardarXDoc(string ruta)
        {
            var settings = new XmlWriterSettings
            {
                Indent             = true,
                IndentChars        = "  ",
                Encoding           = new UTF8Encoding(false),
                OmitXmlDeclaration = false
            };
            using var writer = XmlWriter.Create(ruta, settings);
            _xdoc!.Save(writer);
        }

        // ════════════════════════════════════════════════════════════════
        //  ÁRBOL XML
        // ════════════════════════════════════════════════════════════════

        private void CargarArbolDesdeXDoc()
        {
            treeXml.BeginUpdate();
            treeXml.Nodes.Clear();

            if (_xdoc?.Root == null) { treeXml.EndUpdate(); return; }

            var raiz = CrearTreeNode(_xdoc.Root);
            treeXml.Nodes.Add(raiz);
            AgregarHijos(raiz, _xdoc.Root);
            raiz.Expand();

            treeXml.EndUpdate();
            ActualizarTitulo();
        }

        private void AgregarHijos(TreeNode treeNode, XElement xelem)
        {
            foreach (var hijo in xelem.Elements())
            {
                var tn = CrearTreeNode(hijo);
                treeNode.Nodes.Add(tn);
                AgregarHijos(tn, hijo);
            }
        }

        private static TreeNode CrearTreeNode(XElement elem)
        {
            string texto = BuildNodeLabel(elem);
            var tn = new TreeNode(texto) { Tag = elem };

            // Color según tipo
            if (elem.HasElements)       tn.ForeColor = Color.FromArgb(30, 80, 180);
            else if (elem.HasAttributes) tn.ForeColor = Color.FromArgb(120, 40, 140);
            else                         tn.ForeColor = Color.FromArgb(30, 120, 60);

            return tn;
        }

        private static string BuildNodeLabel(XElement elem)
        {
            var sb = new StringBuilder();
            sb.Append($"<{elem.Name.LocalName}");

            foreach (var attr in elem.Attributes())
                sb.Append($" {attr.Name.LocalName}=\"{attr.Value}\"");

            if (!elem.HasElements && !string.IsNullOrWhiteSpace(elem.Value))
                sb.Append($">  {TruncateText(elem.Value.Trim(), 40)}");

            return sb.ToString();
        }

        private static string TruncateText(string s, int max) =>
            s.Length <= max ? s : s[..max] + "…";

        // ════════════════════════════════════════════════════════════════
        //  PROPIEDADES DEL NODO
        // ════════════════════════════════════════════════════════════════

        private void MostrarPropiedades(TreeNode? node)
        {
            gridPropiedades.Rows.Clear();
            if (node?.Tag is not XElement elem) { lblNodoInfo.Text = ""; return; }

            _actualizando = true;

            // Info del nodo
            string ruta = string.Join(" › ", ObtenerRutaNodo(elem));
            lblNodoInfo.Text = $"Nodo: <{elem.Name.LocalName}>\nRuta: {ruta}\nHijos: {elem.Elements().Count()}  |  Atributos: {elem.Attributes().Count()}";

            // Fila: nombre del elemento
            gridPropiedades.Rows.Add("🏷 Nombre del elemento", elem.Name.LocalName);
            gridPropiedades.Rows[gridPropiedades.Rows.Count - 1].Cells[0].Style.ForeColor = Color.FromArgb(60, 60, 180);
            gridPropiedades.Rows[gridPropiedades.Rows.Count - 1].Cells[0].ReadOnly = true;

            // Fila: valor de texto
            if (!elem.HasElements)
            {
                gridPropiedades.Rows.Add("📝 Valor de texto", elem.Value);
                gridPropiedades.Rows[gridPropiedades.Rows.Count - 1].Cells[0].Style.ForeColor = Color.FromArgb(30, 120, 60);
            }

            // Atributos
            foreach (var attr in elem.Attributes())
            {
                gridPropiedades.Rows.Add($"  @ {attr.Name.LocalName}", attr.Value);
                int rowIdx = gridPropiedades.Rows.Count - 1;
                gridPropiedades.Rows[rowIdx].Cells[0].Style.ForeColor = Color.FromArgb(140, 40, 140);
                gridPropiedades.Rows[rowIdx].Tag = attr;
            }

            _actualizando = false;

            // Refrescar el XML fuente resaltando el nodo seleccionado
            ResaltarEnXmlRaw(elem);
        }

        private static IEnumerable<string> ObtenerRutaNodo(XElement elem)
        {
            var partes = new List<string>();
            var actual = elem;
            while (actual != null)
            {
                partes.Insert(0, actual.Name.LocalName);
                actual = actual.Parent;
            }
            return partes;
        }

        // ════════════════════════════════════════════════════════════════
        //  EDICIÓN DE NODOS
        // ════════════════════════════════════════════════════════════════

        private void AgregarNodoHijo()
        {
            if (_xdoc == null) return;

            XElement? padre = (treeXml.SelectedNode?.Tag as XElement) ?? _xdoc.Root;
            if (padre == null) return;

            string? nombre = Prompt("Agregar nodo hijo", "Nombre del nuevo elemento:");
            if (string.IsNullOrWhiteSpace(nombre)) return;

            // Validar que sea nombre XML válido
            try { XmlConvert.VerifyName(nombre); }
            catch
            {
                MessageBox.Show("Nombre de elemento no válido para XML.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string? valor = Prompt("Valor del nodo", "Valor de texto (vacío si tendrá hijos):");

            var nuevo = new XElement(nombre);
            if (!string.IsNullOrEmpty(valor)) nuevo.Value = valor;

            padre.Add(nuevo);
            MarcarModificado();
            CargarArbolDesdeXDoc();
            RefrescarXmlRaw();

            // Seleccionar el nodo recién creado
            SeleccionarNodoEnArbol(nuevo);
            MostrarEstado($"Nodo <{nombre}> agregado como hijo de <{padre.Name.LocalName}>");
        }

        private void AgregarAtributo()
        {
            if (treeXml.SelectedNode?.Tag is not XElement elem) return;

            string? nombre = Prompt("Agregar atributo", "Nombre del atributo:");
            if (string.IsNullOrWhiteSpace(nombre)) return;

            try { XmlConvert.VerifyName(nombre); }
            catch
            {
                MessageBox.Show("Nombre de atributo no válido.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (elem.Attribute(nombre) != null)
            {
                MessageBox.Show($"El atributo '{nombre}' ya existe en este nodo.", "Duplicado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string valor = Prompt("Valor del atributo", "Valor:") ?? "";
            elem.SetAttributeValue(nombre, valor);

            MarcarModificado();
            MostrarPropiedades(treeXml.SelectedNode);
            ActualizarEtiquetaNodo(treeXml.SelectedNode!, elem);
            RefrescarXmlRaw();
            MostrarEstado($"Atributo '{nombre}' agregado a <{elem.Name.LocalName}>");
        }

        private void EliminarNodoSeleccionado()
        {
            if (treeXml.SelectedNode?.Tag is not XElement elem) return;
            if (elem.Parent == null)
            {
                MessageBox.Show("No se puede eliminar el nodo raíz.", "Operación no permitida",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var res = MessageBox.Show(
                $"¿Eliminar el nodo <{elem.Name.LocalName}> y todos sus hijos?",
                "Confirmar", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (res != DialogResult.Yes) return;

            elem.Remove();
            MarcarModificado();
            CargarArbolDesdeXDoc();
            RefrescarXmlRaw();
            gridPropiedades.Rows.Clear();
            lblNodoInfo.Text = "";
            MostrarEstado($"Nodo eliminado.");
        }

        private void EditarNodoTexto(TreeNode node)
        {
            if (node.Tag is not XElement elem) return;
            if (elem.HasElements) return;   // no editar contenido si tiene hijos

            string? nuevoValor = Prompt($"Editar <{elem.Name.LocalName}>", "Nuevo valor de texto:", elem.Value);
            if (nuevoValor == null) return;

            elem.Value = nuevoValor;
            MarcarModificado();
            ActualizarEtiquetaNodo(node, elem);
            MostrarPropiedades(node);
            RefrescarXmlRaw();
            MostrarEstado($"Valor de <{elem.Name.LocalName}> actualizado.");
        }

        private void AplicarCambioPropiedad(DataGridViewCellEventArgs e)
        {
            if (_actualizando) return;
            if (e.ColumnIndex != 1) return;   // solo columna Valor
            if (treeXml.SelectedNode?.Tag is not XElement elem) return;

            var row  = gridPropiedades.Rows[e.RowIndex];
            string nuevoValor = row.Cells[1].Value?.ToString() ?? "";
            string propiedad  = row.Cells[0].Value?.ToString() ?? "";

            if (propiedad == "🏷 Nombre del elemento")
            {
                // Renombrar elemento
                try
                {
                    XmlConvert.VerifyName(nuevoValor);
                    RenombrarElemento(elem, nuevoValor);
                }
                catch
                {
                    MessageBox.Show("Nombre XML no válido.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    row.Cells[1].Value = elem.Name.LocalName;
                    return;
                }
            }
            else if (propiedad == "📝 Valor de texto")
            {
                elem.Value = nuevoValor;
                ActualizarEtiquetaNodo(treeXml.SelectedNode!, elem);
            }
            else if (row.Tag is XAttribute attr)
            {
                attr.Value = nuevoValor;
                ActualizarEtiquetaNodo(treeXml.SelectedNode!, elem);
            }

            MarcarModificado();
            RefrescarXmlRaw();
        }

        private void RenombrarElemento(XElement elem, string nuevoNombre)
        {
            var nuevo = new XElement(nuevoNombre, elem.Attributes(), elem.Nodes());
            elem.ReplaceWith(nuevo);
            CargarArbolDesdeXDoc();
            SeleccionarNodoEnArbol(nuevo);
        }

        // ════════════════════════════════════════════════════════════════
        //  XML RAW
        // ════════════════════════════════════════════════════════════════

        private void RefrescarXmlRaw()
        {
            if (_xdoc == null) { txtXmlRaw.Clear(); return; }

            try
            {
                var sb = new StringBuilder();
                var settings = new XmlWriterSettings { Indent = true, IndentChars = "  ", OmitXmlDeclaration = false };
                using (var writer = XmlWriter.Create(sb, settings))
                    _xdoc.Save(writer);

                txtXmlRaw.Text = sb.ToString();
                AplicarColorSintaxisXml();
            }
            catch { /* si el XML temporal es inválido, ignorar */ }
        }

        private void AplicarColorSintaxisXml()
        {
            // Colorear de forma simple en el RichTextBox
            var texto = txtXmlRaw.Text;
            txtXmlRaw.SuspendLayout();
            txtXmlRaw.SelectAll();
            txtXmlRaw.SelectionColor = Color.FromArgb(200, 210, 255);  // default

            ColorearPatron(texto, "<!--", "-->",          Color.FromArgb(100, 180, 100));   // comentarios
            ColorearPatron(texto, "\"", "\"",             Color.FromArgb(255, 190, 100));   // valores entre comillas
            ColorearPatronTag(texto);

            txtXmlRaw.ResumeLayout();
        }

        private void ColorearPatron(string texto, string ini, string fin, Color color)
        {
            int pos = 0;
            while ((pos = texto.IndexOf(ini, pos, StringComparison.Ordinal)) >= 0)
            {
                int end = texto.IndexOf(fin, pos + ini.Length, StringComparison.Ordinal);
                if (end < 0) break;
                end += fin.Length;
                txtXmlRaw.Select(pos, end - pos);
                txtXmlRaw.SelectionColor = color;
                pos = end;
            }
        }

        private void ColorearPatronTag(string texto)
        {
            // Colorear <tagName y </tagName en azul claro
            int pos = 0;
            while (pos < texto.Length)
            {
                int ini = texto.IndexOf('<', pos);
                if (ini < 0) break;
                int fin = texto.IndexOf('>', ini);
                if (fin < 0) break;

                string tag = texto.Substring(ini, fin - ini + 1);
                // tag entero en color lavanda
                txtXmlRaw.Select(ini, fin - ini + 1);
                txtXmlRaw.SelectionColor = Color.FromArgb(150, 190, 255);

                // Nombre del elemento en azul brillante
                int nameStart = ini + 1;
                if (nameStart < texto.Length && texto[nameStart] == '/') nameStart++;
                int nameEnd = nameStart;
                while (nameEnd < texto.Length && texto[nameEnd] != ' ' && texto[nameEnd] != '>' && texto[nameEnd] != '/')
                    nameEnd++;
                if (nameEnd > nameStart)
                {
                    txtXmlRaw.Select(nameStart, nameEnd - nameStart);
                    txtXmlRaw.SelectionColor = Color.FromArgb(100, 200, 255);
                }

                pos = fin + 1;
            }
        }

        private void ResaltarEnXmlRaw(XElement elem)
        {
            if (txtXmlRaw.Text.Length == 0) return;
            string buscar = $"<{elem.Name.LocalName}";
            int idx = txtXmlRaw.Text.IndexOf(buscar, StringComparison.Ordinal);
            if (idx >= 0)
            {
                txtXmlRaw.Select(idx, buscar.Length);
                txtXmlRaw.ScrollToCaret();
            }
        }

        private void TogglePanelXmlRaw()
        {
            splitLeft.Panel2Collapsed = !splitLeft.Panel2Collapsed;
        }

        // ════════════════════════════════════════════════════════════════
        //  UI HELPERS
        // ════════════════════════════════════════════════════════════════

        private void SeleccionarNodoEnArbol(XElement elem)
        {
            var nodo = EncontrarTreeNode(treeXml.Nodes, elem);
            if (nodo != null)
            {
                treeXml.SelectedNode = nodo;
                treeXml.SelectedNode.EnsureVisible();
            }
        }

        private static TreeNode? EncontrarTreeNode(TreeNodeCollection nodos, XElement elem)
        {
            foreach (TreeNode tn in nodos)
            {
                if (tn.Tag is XElement e && ReferenceEquals(e, elem)) return tn;
                var encontrado = EncontrarTreeNode(tn.Nodes, elem);
                if (encontrado != null) return encontrado;
            }
            return null;
        }

        private static void ActualizarEtiquetaNodo(TreeNode tn, XElement elem)
        {
            tn.Text = BuildNodeLabel(elem);
        }

        private void MarcarModificado()
        {
            _modificado = true;
            ActualizarTitulo();
        }

        private void ActualizarTitulo()
        {
            string nombre = _rutaActual != null ? Path.GetFileName(_rutaActual) : "Sin archivo";
            string flag   = _modificado ? " *" : "";
            this.Text         = $"Gestor de Archivos XML  —  {nombre}{flag}";
            lblArchivo.Text   = _rutaActual != null ? $"  {_rutaActual}" : "";
            lblTreeTitle.Text = $"  Árbol XML  —  {nombre}{flag}";
        }

        private void ActualizarUI()
        {
            bool hayDoc = _xdoc != null;

            tsmiGuardar.Enabled         = hayDoc;
            tsmiGuardarComo.Enabled     = hayDoc;
            tsmiEliminar.Enabled        = hayDoc && _rutaActual != null;
            tsmiEditar.Enabled          = hayDoc;
            btnGuardarTS.Enabled        = hayDoc;
            btnAgregarNodoTS.Enabled    = hayDoc;
            btnAgregarAtributoTS.Enabled= hayDoc;
            btnEliminarNodoTS.Enabled   = hayDoc;
            btnExpandirTS.Enabled       = hayDoc;
            btnContraerTS.Enabled       = hayDoc;
            btnEliminarArchivoTS.Enabled= hayDoc && _rutaActual != null;

            ActualizarTitulo();
        }

        private void MostrarEstado(string texto) => lblStatus.Text = texto;

        private bool ConfirmarDescartarCambios()
        {
            if (!_modificado) return true;
            var res = MessageBox.Show("Hay cambios sin guardar. ¿Descartar y continuar?",
                "Cambios pendientes", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (res == DialogResult.Yes) return true;
            if (res == DialogResult.No) { GuardarArchivo(); return !_modificado; }
            return false;
        }

        private void ConfirmarSalida(FormClosingEventArgs e)
        {
            if (!_modificado) return;
            var res = MessageBox.Show("Hay cambios sin guardar. ¿Guardar antes de salir?",
                "Cambios pendientes", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (res == DialogResult.Yes)       GuardarArchivo();
            else if (res == DialogResult.Cancel) e.Cancel = true;
        }

        private static string? Prompt(string titulo, string mensaje, string? valorInicial = null)
        {
            using var frm     = new Form { Text = titulo, Size = new Size(420, 140), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
            var lbl           = new Label  { Text = mensaje, Dock = DockStyle.Top, Height = 34, Padding = new Padding(10, 10, 8, 0) };
            var txt           = new TextBox{ Dock = DockStyle.Top, Margin = new Padding(8), Text = valorInicial ?? "" };
            var panelBtn      = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 38, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6, 4, 6, 4) };
            var btnOk         = new Button { Text = "Aceptar",  DialogResult = DialogResult.OK,     Width = 80 };
            var btnCancelar   = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Width = 80 };
            frm.AcceptButton  = btnOk;
            frm.CancelButton  = btnCancelar;
            panelBtn.Controls.AddRange(new Control[] { btnCancelar, btnOk });
            frm.Controls.AddRange(new Control[] { lbl, txt, panelBtn });
            txt.SelectAll();
            return frm.ShowDialog() == DialogResult.OK ? txt.Text : null;
        }
    }
}
