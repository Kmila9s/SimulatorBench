-- Ejerce: memoria de 4 palabras de 16 bits con una escritura sincrona y dos puertos de lectura asincronos (estilo banco de registros de CPU).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity arm_dual_read4x16 is
  port (
    clk   : in  std_logic;
    we    : in  std_logic;
    wsel  : in  unsigned(1 downto 0);
    wdata : in  std_logic_vector(15 downto 0);
    asel  : in  unsigned(1 downto 0);
    bsel  : in  unsigned(1 downto 0);
    a_out : out std_logic_vector(15 downto 0);
    b_out : out std_logic_vector(15 downto 0)
  );
end entity arm_dual_read4x16;

architecture rtl of arm_dual_read4x16 is
  type regs_t is array (0 to 3) of std_logic_vector(15 downto 0);
  signal regs : regs_t := (others => (others => '0'));
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if we = '1' then
        regs(to_integer(wsel)) <= wdata;
      end if;
    end if;
  end process;

  a_out <= regs(to_integer(asel));
  b_out <= regs(to_integer(bsel));
end architecture rtl;
